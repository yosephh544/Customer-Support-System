using Implementation.Datas;
using Implementation.DTO.Commercial;
using Implementation.DTO.Common;
using Implementation.DTO.Organizations;
using Implementation.Exceptions;
using Implementation.Helpers;
using Implementation.Interfaces.Commercial;
using Implementation.Interfaces.Notifications;
using Infrustructure.Enums;
using Infrustructure.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Implementation.Services.Commercial;

public class LeadService : ILeadService
{
    private readonly ApplicationDbContext _context;
    private readonly INotificationService _notificationService;
    private readonly ILogger<LeadService> _logger;

    public LeadService(
        ApplicationDbContext context,
        INotificationService notificationService,
        ILogger<LeadService> logger)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<PagedResult<LeadDto>> GetLeadsAsync(LeadFilterRequest filter)
    {
        var query = _context.Leads
            .AsNoTracking()
            .Include(l => l.Campaign)
            .Include(l => l.AssignedSalesUser)
            .AsQueryable();

        if (filter.Stage.HasValue)
            query = query.Where(l => l.Stage == filter.Stage.Value);

        if (filter.Source.HasValue)
            query = query.Where(l => l.Source == filter.Source.Value);

        if (filter.CampaignId.HasValue)
            query = query.Where(l => l.CampaignId == filter.CampaignId.Value);

        if (!string.IsNullOrWhiteSpace(filter.Region))
            query = query.Where(l => l.Region.ToLower() == filter.Region.Trim().ToLower());

        if (!string.IsNullOrWhiteSpace(filter.AssignedSalesUserId))
            query = query.Where(l => l.AssignedSalesUserId == filter.AssignedSalesUserId);

        if (filter.MarketingSourcesOnly)
            query = query.Where(l => l.Source == LeadSource.Website || l.Source == LeadSource.Campaign || l.Source == LeadSource.InboundInquiry);

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim().ToLower();
            query = query.Where(l =>
                l.FullName.ToLower().Contains(term) ||
                l.OrganizationName.ToLower().Contains(term) ||
                l.Email.ToLower().Contains(term) ||
                l.PhoneNumber.Contains(term));
        }

        var totalCount = await query.CountAsync();

        // Default ordering: Most recent and highest estimated value first
        query = query.OrderByDescending(l => l.CreatedAt);

        var leads = await query
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        return new PagedResult<LeadDto>(leads.Select(MapToDto).ToList(), totalCount, filter.PageNumber, filter.PageSize);
    }

    public async Task<LeadDto> GetLeadByIdAsync(Guid id)
    {
        var lead = await _context.Leads
            .Include(l => l.Campaign)
            .Include(l => l.AssignedSalesUser)
            .FirstOrDefaultAsync(l => l.Id == id);

        if (lead == null)
            throw new NotFoundException("Commercial opportunity/lead not found.");

        return MapToDto(lead);
    }

    public async Task<LeadDto> CreateLeadAsync(CreateLeadDto request, string? currentUserId)
    {
        if (request.CampaignId.HasValue)
        {
            var campaignExists = await _context.Campaigns.AnyAsync(c => c.Id == request.CampaignId.Value);
            if (!campaignExists)
                throw new BadRequestException("Referenced campaign not found.");
        }

        await ValidateAssigneeAsync(request.AssignedSalesUserId);

        var lead = new Lead
        {
            FullName = request.FullName.Trim(),
            OrganizationName = request.OrganizationName.Trim(),
            Email = request.Email.Trim().ToLower(),
            PhoneNumber = request.PhoneNumber.Trim(),
            Region = string.IsNullOrWhiteSpace(request.Region) ? "Addis Ababa" : request.Region.Trim(),
            Source = request.Source,
            Stage = LeadStage.New,
            CampaignId = request.CampaignId,
            EstimatedValueETB = request.EstimatedValueETB,
            InterestedModules = request.InterestedModules?.Trim(),
            Notes = request.Notes?.Trim(),
            AssignedSalesUserId = request.AssignedSalesUserId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Leads.Add(lead);
        await _context.SaveChangesAsync();

        await NotifyAssigneeAsync(lead.AssignedSalesUserId, lead);

        return await GetLeadByIdAsync(lead.Id);
    }

    public async Task<LeadDto> UpdateLeadAsync(Guid id, UpdateLeadDto request, string? currentUserId)
    {
        var lead = await _context.Leads.FindAsync(id);
        if (lead == null)
            throw new NotFoundException("Lead not found.");

        var previousAssignee = lead.AssignedSalesUserId;
        if (!string.Equals(previousAssignee, request.AssignedSalesUserId, StringComparison.OrdinalIgnoreCase))
        {
            await ValidateAssigneeAsync(request.AssignedSalesUserId);
        }

        lead.FullName = request.FullName.Trim();
        lead.OrganizationName = request.OrganizationName.Trim();
        lead.Email = request.Email.Trim().ToLower();
        lead.PhoneNumber = request.PhoneNumber.Trim();
        lead.Region = request.Region.Trim();
        lead.Source = request.Source;
        lead.Stage = request.Stage;
        lead.CampaignId = request.CampaignId;
        lead.EstimatedValueETB = request.EstimatedValueETB;
        lead.InterestedModules = request.InterestedModules?.Trim();
        lead.Notes = request.Notes?.Trim();
        lead.LostReason = request.LostReason?.Trim();
        lead.AssignedSalesUserId = request.AssignedSalesUserId;
        lead.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        if (!string.Equals(previousAssignee, lead.AssignedSalesUserId, StringComparison.OrdinalIgnoreCase))
        {
            await NotifyAssigneeAsync(lead.AssignedSalesUserId, lead);
        }

        return await GetLeadByIdAsync(lead.Id);
    }

    public async Task<LeadDto> SubmitPublicLeadAsync(PublicLeadSubmissionDto request)
    {
        // Anonymous submissions may only credit a campaign that is running right now (L3).
        if (request.CampaignId.HasValue)
        {
            var nowUtc = DateTime.UtcNow;
            var campaignIsLive = await _context.Campaigns.AnyAsync(c =>
                c.Id == request.CampaignId.Value &&
                c.Status == CampaignStatus.Active &&
                c.StartDate <= nowUtc &&
                c.EndDate >= nowUtc);
            if (!campaignIsLive)
            {
                request.CampaignId = null;
            }
        }

        var lead = new Lead
        {
            FullName = request.FullName.Trim(),
            OrganizationName = request.OrganizationName.Trim(),
            Email = request.Email.Trim().ToLower(),
            PhoneNumber = request.PhoneNumber.Trim(),
            Region = string.IsNullOrWhiteSpace(request.Region) ? "Addis Ababa" : request.Region.Trim(),
            Source = LeadSource.Website,
            Stage = LeadStage.New,
            CampaignId = request.CampaignId,
            EstimatedValueETB = 0m,
            InterestedModules = request.InterestedModules?.Trim(),
            Notes = request.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _context.Leads.Add(lead);
        await _context.SaveChangesAsync();

        // Notify leadership of new inbound commercial inquiry
        try
        {
            await _notificationService.CreateNotificationForRoleAsync(
                UserRole.Director,
                "New Inbound Commercial Lead",
                $"Inquiry received from {lead.FullName} ({lead.OrganizationName}): '{lead.InterestedModules ?? "General Demo"}'",
                "LeadInquiry");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send notification for new inbound lead");
        }

        return await GetLeadByIdAsync(lead.Id);
    }

    public async Task<ConvertLeadResultDto> ConvertLeadToClientAsync(
        Guid leadId,
        ConvertLeadDto request,
        ContractDocumentData contractDocument,
        string? currentUserId)
    {
        OrganizationContractRules.ValidateDates(request.ContractStartDate, request.ContractEndDate);
        OrganizationContractRules.ValidateDocument(contractDocument);
        if (request.ServiceCatalogItemIds == null || request.ServiceCatalogItemIds.Count == 0)
        {
            throw new BadRequestException("Select at least one project or service from the catalog.");
        }

        var selectedServiceIds = request.ServiceCatalogItemIds.Distinct().ToList();
        var selectedServices = await _context.ServiceCatalogItems
            .Where(item => item.IsActive && selectedServiceIds.Contains(item.Id))
            .Select(item => item.Id)
            .ToListAsync();
        if (selectedServices.Count != selectedServiceIds.Count)
        {
            throw new BadRequestException("One or more selected catalog projects or services are unavailable.");
        }

        var lead = await _context.Leads.FindAsync(leadId);
        if (lead == null)
            throw new NotFoundException("Commercial lead not found.");

        if (lead.ConvertedOrganizationId.HasValue)
        {
            var existingOrg = await _context.Organizations.FindAsync(lead.ConvertedOrganizationId.Value);
            throw new BadRequestException($"Lead was already converted to organization: '{existingOrg?.Name ?? "Client"}' on {lead.ConvertedDate:yyyy-MM-dd}.");
        }

        // Only a deal that is being closed can become a customer (L8).
        if (lead.Stage is not (LeadStage.Negotiation or LeadStage.Won))
        {
            throw new BadRequestException($"Only leads in Negotiation or Won can be converted. This lead is in {lead.Stage}.");
        }

        if (!string.IsNullOrWhiteSpace(request.PrimarySupportSpecialistUserId))
        {
            var specialistIsSupportStaff = await _context.Users.AnyAsync(u =>
                u.Id == request.PrimarySupportSpecialistUserId &&
                u.IsActive &&
                (u.Role == UserRole.SupportAgent || u.Role == UserRole.SupportHead));
            if (!specialistIsSupportStaff)
            {
                throw new BadRequestException("The primary support specialist must be an active support agent or support head.");
            }
        }

        // 1. Create Organization
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var organization = new Organization
        {
            Name = lead.OrganizationName.Trim(),
            Email = lead.Email.Trim(),
            Phone = lead.PhoneNumber.Trim(),
            Address = lead.Region.Trim(),
            IsActive = request.ContractStartDate <= today && request.ContractEndDate >= today,
            CreatedAt = DateTime.UtcNow
        };
        _context.Organizations.Add(organization);
        _context.OrganizationServiceSubscriptions.AddRange(selectedServiceIds.Select(itemId =>
            new OrganizationServiceSubscription
            {
                OrganizationId = organization.Id,
                ServiceCatalogItemId = itemId,
                AddedAt = DateTime.UtcNow
            }));

        // 2. Create Primary Contact Person
        var contactPerson = new ContactPerson
        {
            OrganizationId = organization.Id,
            FullName = lead.FullName.Trim(),
            Phone = lead.PhoneNumber.Trim(),
            Email = lead.Email.Trim(),
            JobTitle = "Primary Contact / Decision Maker",
            IsPrimary = true,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _context.ContactPersons.Add(contactPerson);

        // 3. Create Active Project
        var project = new Project
        {
            Name = $"{lead.OrganizationName} - Enterprise Suite",
            Description = $"Provisioned from commercial acquisition. Interested Scope: {lead.InterestedModules ?? "Full Suite"}",
            Status = ProjectStatus.Active,
            StartDate = DateTime.UtcNow,
            SupportWindowMonths = request.SupportWindowMonths > 0 ? request.SupportWindowMonths : 12,
            ContactPersonName = lead.FullName.Trim(),
            ContactPersonPhone = lead.PhoneNumber.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        _context.Projects.Add(project);
        _context.OrganizationProjects.Add(new OrganizationProject
        {
            OrganizationId = organization.Id,
            ProjectId = project.Id,
            AddedAt = DateTime.UtcNow
        });
        _context.OrganizationContracts.Add(OrganizationContractRules.Create(
            organization.Id,
            project.Id,
            request.ContractStartDate,
            request.ContractEndDate,
            contractDocument));

        // Link contact person's primary project
        contactPerson.ProjectId = project.Id;

        // 4. Provision Project Modules from Interested Modules
        int moduleCount = 0;
        if (!string.IsNullOrWhiteSpace(lead.InterestedModules))
        {
            var moduleNames = lead.InterestedModules
                .Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(m => m.Trim())
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct();

            foreach (var modName in moduleNames)
            {
                var projectModule = new ProjectModule
                {
                    ProjectId = project.Id,
                    Name = modName,
                    Version = "v2.0",
                    Description = "Active deployment module",
                    ContactPersonName = lead.FullName.Trim(),
                    ContactPersonPhone = lead.PhoneNumber.Trim(),
                    CreatedAt = DateTime.UtcNow
                };
                _context.ProjectModules.Add(projectModule);
                moduleCount++;
            }
        }
        else
        {
            // Default core module
            var defaultModule = new ProjectModule
            {
                ProjectId = project.Id,
                Name = "Core DAFTECH Enterprise Suite",
                Version = "v2.0",
                Description = "Core platform configuration",
                ContactPersonName = lead.FullName.Trim(),
                ContactPersonPhone = lead.PhoneNumber.Trim(),
                CreatedAt = DateTime.UtcNow
            };
            _context.ProjectModules.Add(defaultModule);
            moduleCount = 1;
        }

        // 5. Optional Initial Support Specialist Assignment
        if (!string.IsNullOrWhiteSpace(request.PrimarySupportSpecialistUserId))
        {
            var specialist = await _context.Users.FindAsync(request.PrimarySupportSpecialistUserId);
            if (specialist != null)
            {
                var assignment = new SupportAssignment
                {
                    UserId = specialist.Id,
                    ProjectId = project.Id,
                    DailyTouchpointTarget = 1,
                    CreatedAt = DateTime.UtcNow
                };
                _context.SupportAssignments.Add(assignment);
            }
        }

        // 6. Audit Lead as Won & Converted
        lead.Stage = LeadStage.Won;
        lead.ConvertedOrganizationId = organization.Id;
        lead.ConvertedDate = DateTime.UtcNow;
        lead.UpdatedAt = DateTime.UtcNow;

        await AddOrganizationContractNotificationsAsync(organization, request);

        // Single atomic commit for entire customer onboarding hierarchy
        await _context.SaveChangesAsync();

        return new ConvertLeadResultDto
        {
            OrganizationId = organization.Id,
            OrganizationName = organization.Name,
            ProjectId = project.Id,
            ProjectName = project.Name,
            ContactPersonId = contactPerson.Id,
            ContactPersonName = contactPerson.FullName,
            ModulesProvisionedCount = moduleCount,
            Message = $"Opportunity successfully converted to client account '{organization.Name}' with support coverage from {request.ContractStartDate:yyyy-MM-dd} to {request.ContractEndDate:yyyy-MM-dd}."
        };
    }

    private async Task AddOrganizationContractNotificationsAsync(Organization organization, ConvertLeadDto request)
    {
        var targetUserIds = await _context.Users
            .AsNoTracking()
            .Where(user => user.IsActive &&
                (user.Role == UserRole.SupportHead || user.Role == UserRole.MarketingHead))
            .Select(user => user.Id)
            .Distinct()
            .ToListAsync();

        var notificationMessage =
            $"'{organization.Name}' was onboarded with support coverage from {request.ContractStartDate:yyyy-MM-dd} to {request.ContractEndDate:yyyy-MM-dd}.";
        _context.Notifications.AddRange(targetUserIds.Select(userId => new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = "New Customer Contract",
            Message = notificationMessage,
            Type = "ContractCreated",
            RelatedEntityId = organization.Id.ToString(),
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        }));
    }

    public async Task<LeadPipelineSummaryDto> GetPipelineSummaryAsync(string? assignedSalesUserId = null)
    {
        var leadsQuery = _context.Leads.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(assignedSalesUserId))
        {
            leadsQuery = leadsQuery.Where(l => l.AssignedSalesUserId == assignedSalesUserId);
        }

        var allLeads = await leadsQuery.ToListAsync();

        int total = allLeads.Count;
        decimal totalPipelineVal = allLeads.Where(l => l.Stage != LeadStage.Lost).Sum(l => l.EstimatedValueETB);
        decimal wonVal = allLeads.Where(l => l.Stage == LeadStage.Won).Sum(l => l.EstimatedValueETB);

        int closedDeals = allLeads.Count(l => l.Stage == LeadStage.Won || l.Stage == LeadStage.Lost);
        int wonDeals = allLeads.Count(l => l.Stage == LeadStage.Won);

        double winRate = closedDeals > 0 ? Math.Round((double)wonDeals / closedDeals * 100.0, 1) : 0.0;

        var stageCounts = allLeads.GroupBy(l => l.Stage.ToString()).ToDictionary(g => g.Key, g => g.Count());
        var stageValues = allLeads.GroupBy(l => l.Stage.ToString()).ToDictionary(g => g.Key, g => g.Sum(x => x.EstimatedValueETB));
        var sourceDist = allLeads.GroupBy(l => l.Source.ToString()).ToDictionary(g => g.Key, g => g.Count());

        return new LeadPipelineSummaryDto
        {
            TotalLeads = total,
            TotalPipelineValueETB = totalPipelineVal,
            WonRevenueETB = wonVal,
            WinRatePercentage = winRate,
            StageCounts = stageCounts,
            StageValuesETB = stageValues,
            SourceDistribution = sourceDist
        };
    }

    private async Task ValidateAssigneeAsync(string? assigneeUserId)
    {
        if (string.IsNullOrWhiteSpace(assigneeUserId))
            return;

        var assignee = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == assigneeUserId);

        if (assignee == null || !assignee.IsActive ||
            (assignee.Role != UserRole.Sales && assignee.Role != UserRole.CustomerRelations))
        {
            throw new BadRequestException("Leads can only be assigned to an active Sales or Customer Relations user.");
        }
    }

    private async Task NotifyAssigneeAsync(string? assigneeUserId, Lead lead)
    {
        if (string.IsNullOrWhiteSpace(assigneeUserId))
            return;

        try
        {
            await _notificationService.CreateNotificationAsync(
                assigneeUserId,
                "New Lead Assigned",
                $"You have been assigned '{lead.OrganizationName}' ({lead.FullName}) in the commercial pipeline.",
                "LeadAssignment",
                lead.Id.ToString());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to notify assignee {UserId} for lead {LeadId}", assigneeUserId, lead.Id);
        }
    }

    private static LeadDto MapToDto(Lead l)
    {
        return new LeadDto
        {
            Id = l.Id,
            FullName = l.FullName,
            OrganizationName = l.OrganizationName,
            Email = l.Email,
            PhoneNumber = l.PhoneNumber,
            Region = l.Region,
            Source = l.Source,
            Stage = l.Stage,
            CampaignId = l.CampaignId,
            CampaignTitle = l.Campaign?.Title,
            EstimatedValueETB = l.EstimatedValueETB,
            InterestedModules = l.InterestedModules,
            Notes = l.Notes,
            LostReason = l.LostReason,
            AssignedSalesUserId = l.AssignedSalesUserId,
            AssignedSalesUserName = l.AssignedSalesUser?.FullName,
            ConvertedOrganizationId = l.ConvertedOrganizationId,
            ConvertedDate = l.ConvertedDate,
            CreatedAt = l.CreatedAt
        };
    }
}
