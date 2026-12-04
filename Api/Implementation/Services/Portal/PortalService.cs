using Implementation.Datas;
using Implementation.DTO.Common;
using Implementation.DTO.Portal;
using Implementation.DTO.Tickets;
using Implementation.Exceptions;
using Implementation.Helpers;
using Implementation.Interfaces.Notifications;
using Implementation.Interfaces.Portal;
using Implementation.Interfaces.Tickets;
using Infrustructure.Enums;
using Infrustructure.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Implementation.Services.Portal;

public class PortalService : IPortalService
{
    private readonly ApplicationDbContext _context;
    private readonly ITicketService _ticketService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<PortalService> _logger;

    public PortalService(
        ApplicationDbContext context,
        ITicketService ticketService,
        INotificationService notificationService,
        ILogger<PortalService> logger)
    {
        _context = context;
        _ticketService = ticketService;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<PortalDashboardDto> GetClientDashboardAsync(Guid organizationId)
    {
        var org = await _context.Organizations
            .AsNoTracking()
            .Include(o => o.Projects)
                .ThenInclude(p => p.ProjectModules)
            .FirstOrDefaultAsync(o => o.Id == organizationId);

        if (org == null)
            throw new NotFoundException("Client organization profile not found.");

        var nowUtc = DateTime.UtcNow;

        // Active Projects & Warranty Coverage
        var projectSummaries = org.Projects.Select(p =>
        {
            var warrantyStart = p.StartDate ?? p.CreatedAt;
            var warrantyExpiry = warrantyStart.AddMonths(p.SupportWindowMonths > 0 ? p.SupportWindowMonths : 12);
            bool isWarrantyActive = nowUtc <= warrantyExpiry;
            int daysRemaining = isWarrantyActive ? (int)(warrantyExpiry - nowUtc).TotalDays : 0;

            return new PortalProjectSummaryDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                StartDate = p.StartDate,
                SupportWindowMonths = p.SupportWindowMonths,
                WarrantyExpiryDate = warrantyExpiry,
                IsWarrantyActive = isWarrantyActive,
                DaysRemainingInWarranty = daysRemaining,
                ModuleNames = p.ProjectModules.Select(m => m.Name).ToList()
            };
        }).ToList();

        // Ticket counts strictly scoped to this organization
        var orgTickets = await _context.Tickets
            .AsNoTracking()
            .Where(t => t.OrganizationId == organizationId)
            .ToListAsync();

        int activeTickets = orgTickets.Count(t => t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed);
        int breachedTickets = orgTickets.Count(t => t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed && nowUtc > t.SlaDeadline);

        int pendingRequests = await _context.PortalServiceRequests
            .AsNoTracking()
            .CountAsync(r => r.OrganizationId == organizationId && r.Status == PortalRequestStatus.Pending);

        // Recent 5 tickets (messages will have internal notes filtered)
        var recentTicketDtos = await _ticketService.GetTicketsAsync(new TicketFilterRequest
        {
            OrganizationId = organizationId,
            PageNumber = 1,
            PageSize = 5
        });

        return new PortalDashboardDto
        {
            OrganizationId = org.Id,
            OrganizationName = org.Name,
            Email = org.Email,
            Phone = org.Phone,
            Address = org.Address,
            ActiveTicketsCount = activeTickets,
            PendingRequestsCount = pendingRequests,
            BreachedTicketsCount = breachedTickets,
            ActiveProjects = projectSummaries,
            RecentTickets = recentTicketDtos.Items.Select(SanitizeForPortal).ToList()
        };
    }

    public async Task<PagedResult<TicketDto>> GetClientTicketsAsync(Guid organizationId, TicketFilterRequest filter)
    {
        // Enforce organization multi-tenant constraint
        filter.OrganizationId = organizationId;
        var result = await _ticketService.GetTicketsAsync(filter);
        foreach (var ticket in result.Items)
        {
            SanitizeForPortal(ticket);
        }
        return result;
    }

    public async Task<TicketDto> SubmitClientTicketAsync(Guid organizationId, string userId, CreatePortalTicketDto request)
    {
        var project = await _context.Projects.FirstOrDefaultAsync(p => p.Id == request.ProjectId && p.Organizations.Any(o => o.Id == organizationId));
        if (project == null)
            throw new BadRequestException("Selected project does not belong to your organization.");

        var customerSaysBlocker = request.Priority >= TicketPriority.Blocker;

        var createDto = new CreateTicketDto
        {
            OrganizationId = organizationId,
            ProjectId = request.ProjectId,
            ProjectModuleId = request.ProjectModuleId,
            Title = request.Title.Trim(),
            Description = customerSaysBlocker
                ? request.Description.Trim() + "\n\n[Customer marked this as a Blocker. Confirm and raise the priority during triage.]"
                : request.Description.Trim(),
            Category = request.Category,
            FailureType = request.FailureType,
            // Customers can request up to High; Blocker (the tightest SLA) is set by support staff after triage (L7).
            Priority = customerSaysBlocker ? TicketPriority.High : request.Priority,
            Channel = SupportChannel.WebPortal
        };

        var ticket = await _ticketService.CreateTicketAsync(createDto, userId);

        // Notify support team of new client ticket
        try
        {
            await _notificationService.CreateNotificationForRoleAsync(
                UserRole.SupportHead,
                "New Client Portal Ticket",
                $"Client logged ticket {ticket.TicketNumber} ({ticket.Priority}): '{ticket.Title}'",
                "ClientTicketSubmitted");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send notification for client portal ticket");
        }

        return SanitizeForPortal(ticket);
    }

    public async Task<TicketDto> GetClientTicketByIdAsync(Guid organizationId, Guid ticketId)
    {
        var ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId && t.OrganizationId == organizationId);
        if (ticket == null)
            throw new NotFoundException("Support ticket not found.");

        var ticketDto = await _ticketService.GetTicketByIdAsync(ticketId);

        // Strips internal staff notes and staff identifiers from the client view
        return SanitizeForPortal(ticketDto);
    }

    public async Task<TicketMessageDto> AddClientTicketMessageAsync(Guid organizationId, Guid ticketId, string userId, string message)
    {
        var ticket = await _context.Tickets.FirstOrDefaultAsync(t => t.Id == ticketId && t.OrganizationId == organizationId);
        if (ticket == null)
            throw new NotFoundException("Support ticket not found.");

        await OrganizationContractRules.EnsureProjectCoverageAsync(_context, organizationId, ticket.ProjectId);

        var created = await _ticketService.AddMessageAsync(ticketId, new CreateTicketMessageDto
        {
            Message = message.Trim(),
            IsInternalNote = false // Clients can NEVER submit internal staff notes
        }, userId);
        created.SenderUserId = string.Empty;
        return created;
    }

    public async Task<List<PortalServiceRequestDto>> GetClientServiceRequestsAsync(Guid organizationId)
    {
        var requests = await _context.PortalServiceRequests
            .AsNoTracking()
            .Include(r => r.Organization)
            .Include(r => r.Project)
            .Include(r => r.SubmittedByUser)
            .Where(r => r.OrganizationId == organizationId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return requests.Select(MapToDto).ToList();
    }

    public async Task<PortalServiceRequestDto> SubmitServiceRequestAsync(Guid organizationId, string userId, CreatePortalServiceRequestDto request)
    {
        var project = await _context.Projects.FirstOrDefaultAsync(p => p.Id == request.ProjectId && p.Organizations.Any(o => o.Id == organizationId));
        if (project == null)
            throw new BadRequestException("Selected project does not belong to your organization.");

        await OrganizationContractRules.EnsureProjectCoverageAsync(_context, organizationId, project.Id);

        var serviceRequest = new PortalServiceRequest
        {
            OrganizationId = organizationId,
            ProjectId = request.ProjectId,
            RequestType = request.RequestType,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Status = PortalRequestStatus.Pending,
            SubmittedByUserId = userId,
            CreatedAt = DateTime.UtcNow
        };

        _context.PortalServiceRequests.Add(serviceRequest);
        await _context.SaveChangesAsync();

        // Notify leadership and the marketing team of client expansion interest
        try
        {
            await _notificationService.CreateNotificationForRoleAsync(
                UserRole.Director,
                "Customer Service Expansion Request",
                $"Client '{project.Name}' requested {request.RequestType}: '{request.Title}'",
                "ClientExpansionRequest");
            await _notificationService.CreateNotificationForRoleAsync(
                UserRole.MarketingHead,
                "Customer Service Expansion Request",
                $"Client '{project.Name}' requested {request.RequestType}: '{request.Title}'",
                "ClientExpansionRequest");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send notification for service request");
        }

        return await GetServiceRequestByIdAsync(serviceRequest.Id);
    }

    public async Task<PortalServiceRequestDto> ReviewServiceRequestAsync(Guid requestId, ReviewPortalServiceRequestDto request, string reviewerUserId)
    {
        var serviceRequest = await _context.PortalServiceRequests
            .Include(r => r.Organization)
            .Include(r => r.Project)
            .Include(r => r.SubmittedByUser)
            .FirstOrDefaultAsync(r => r.Id == requestId);

        if (serviceRequest == null)
            throw new NotFoundException("Portal service request not found.");

        serviceRequest.Status = request.Status;
        serviceRequest.ReviewNotes = request.ReviewNotes?.Trim();
        serviceRequest.UpdatedAt = DateTime.UtcNow;

        // A request about a project the customer already uses is Customer Relations' job, not a new sale:
        // put the account at the top of its relationship manager's follow-up list.
        string? notifyManagerId = null;
        Guid? accountId = null;
        if (request.GenerateCommercialOpportunity)
        {
            var account = await _context.ClientAccounts.FirstOrDefaultAsync(a =>
                a.OrganizationId == serviceRequest.OrganizationId && a.ProjectId == serviceRequest.ProjectId);
            if (account == null)
            {
                account = new ClientAccount
                {
                    OrganizationId = serviceRequest.OrganizationId,
                    ProjectId = serviceRequest.ProjectId,
                    CreatedAt = DateTime.UtcNow
                };
                _context.ClientAccounts.Add(account);
            }

            account.IsActive = true;
            account.NextFollowUpDate = DateOnly.FromDateTime(DateTime.UtcNow);
            account.UpdatedAt = DateTime.UtcNow;
            notifyManagerId = account.RelationshipManagerUserId;
            accountId = account.Id;
        }

        await _context.SaveChangesAsync();

        if (accountId.HasValue)
        {
            var message = $"{serviceRequest.Organization.Name} asked about '{serviceRequest.Title}' ({serviceRequest.RequestType}) on {serviceRequest.Project.Name}. Please follow up.";
            try
            {
                if (notifyManagerId != null)
                    await _notificationService.CreateNotificationAsync(notifyManagerId, "Customer Request to Follow Up", message, "ClientAccountRequest", accountId.Value.ToString());
                else
                    await _notificationService.CreateNotificationForRoleAsync(UserRole.MarketingHead, "Customer Request Needs an Owner", message + " No relationship manager is assigned yet.", "ClientAccountRequest", accountId.Value.ToString());
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to notify about portal request {RequestId}", serviceRequest.Id);
            }
        }

        return MapToDto(serviceRequest);
    }

    private async Task<PortalServiceRequestDto> GetServiceRequestByIdAsync(Guid id)
    {
        var request = await _context.PortalServiceRequests
            .Include(r => r.Organization)
            .Include(r => r.Project)
            .Include(r => r.SubmittedByUser)
            .FirstAsync(r => r.Id == id);

        return MapToDto(request);
    }

    /// <summary>
    /// Customers see who is handling a ticket by name only. Staff user ids and e-mail
    /// addresses, and internal notes, never leave through the portal.
    /// </summary>
    private static TicketDto SanitizeForPortal(TicketDto ticket)
    {
        ticket.AssignedToUserId = null;
        ticket.AssignedToUserEmail = null;
        ticket.RecentMessages = ticket.RecentMessages
            .Where(m => !m.IsInternalNote)
            .Select(m =>
            {
                m.SenderUserId = string.Empty;
                return m;
            })
            .ToList();
        return ticket;
    }

    private static PortalServiceRequestDto MapToDto(PortalServiceRequest r)
    {
        return new PortalServiceRequestDto
        {
            Id = r.Id,
            OrganizationId = r.OrganizationId,
            OrganizationName = r.Organization?.Name ?? string.Empty,
            ProjectId = r.ProjectId,
            ProjectName = r.Project?.Name ?? string.Empty,
            RequestType = r.RequestType,
            Title = r.Title,
            Description = r.Description,
            Status = r.Status,
            SubmittedByUserId = r.SubmittedByUserId,
            SubmittedByUserName = r.SubmittedByUser?.FullName ?? "Client Contact",
            ReviewNotes = r.ReviewNotes,
            CreatedAt = r.CreatedAt
        };
    }
}
