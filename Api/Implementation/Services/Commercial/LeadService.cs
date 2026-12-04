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
            .Include(l => l.Project)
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
            .Include(l => l.Project)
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

        if (!request.ExistingOrganizationId.HasValue)
        {
            await EnsureNotAnExistingCustomerAsync(request.OrganizationName);
        }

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

        await ApplyOpportunityTargetAsync(lead, request.ExistingOrganizationId, request.ProjectId);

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
        // Left out, the customer and project links are kept (older screens don't send them).
        var targetOrganizationId = request.ExistingOrganizationId ?? lead.ExistingOrganizationId;
        var targetProjectId = request.ProjectId ?? lead.ProjectId;
        if (!lead.ConvertedOrganizationId.HasValue &&
            (lead.ExistingOrganizationId != targetOrganizationId || lead.ProjectId != targetProjectId))
        {
            await ApplyOpportunityTargetAsync(lead, targetOrganizationId, targetProjectId);
        }
        else if (lead.ExistingOrganizationId.HasValue)
        {
            // An existing customer's name comes from its organization record.
            lead.OrganizationName = await _context.Organizations.IgnoreQueryFilters()
                .Where(o => o.Id == lead.ExistingOrganizationId.Value)
                .Select(o => o.Name)
                .FirstOrDefaultAsync() ?? lead.OrganizationName;
        }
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

        if (!string.IsNullOrWhiteSpace(request.RelationshipManagerUserId))
        {
            var isCustomerRelations = await _context.Users.AnyAsync(u =>
                u.Id == request.RelationshipManagerUserId &&
                u.IsActive &&
                u.Role == UserRole.CustomerRelations);
            if (!isCustomerRelations)
            {
                throw new BadRequestException("The relationship manager must be an active Customer Relations user.");
            }
        }

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var coveredToday = request.ContractStartDate <= today && request.ContractEndDate >= today;

        // 1. Organization: a new customer, or the existing customer this lead was raised for.
        var isExistingCustomer = lead.ExistingOrganizationId.HasValue;
        Organization organization;
        if (isExistingCustomer)
        {
            organization = await _context.Organizations
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(o => o.Id == lead.ExistingOrganizationId!.Value)
                ?? throw new BadRequestException("The customer organization on this lead no longer exists.");
            if (coveredToday)
            {
                organization.IsActive = true;
                organization.UpdatedAt = now;
            }
        }
        else
        {
            await EnsureNotAnExistingCustomerAsync(lead.OrganizationName);
            organization = new Organization
            {
                Name = lead.OrganizationName.Trim(),
                Email = lead.Email.Trim(),
                Phone = lead.PhoneNumber.Trim(),
                Address = lead.Region.Trim(),
                IsActive = coveredToday,
                CreatedAt = now
            };
            _context.Organizations.Add(organization);
        }

        var existingSubscriptions = isExistingCustomer
            ? await _context.OrganizationServiceSubscriptions
                .Where(subscription => subscription.OrganizationId == organization.Id)
                .Select(subscription => subscription.ServiceCatalogItemId)
                .ToListAsync()
            : new List<Guid>();
        _context.OrganizationServiceSubscriptions.AddRange(selectedServiceIds
            .Where(itemId => !existingSubscriptions.Contains(itemId))
            .Select(itemId => new OrganizationServiceSubscription
            {
                OrganizationId = organization.Id,
                ServiceCatalogItemId = itemId,
                AddedAt = now
            }));

        // 2. Project: one we already deliver to others, or a new one registered by Sales.
        var existingProjectId = request.ExistingProjectId ?? lead.ProjectId;
        Project project;
        var moduleCount = 0;
        if (existingProjectId.HasValue)
        {
            project = await _context.Projects.FirstOrDefaultAsync(p => p.Id == existingProjectId.Value)
                ?? throw new BadRequestException("The selected project was not found.");
            if (isExistingCustomer)
            {
                await EnsureOrganizationDoesNotUseProjectAsync(organization.Id, project.Id);
            }
        }
        else
        {
            var projectName = string.IsNullOrWhiteSpace(request.NewProjectName)
                ? $"{organization.Name} - Enterprise Suite"
                : request.NewProjectName.Trim();
            project = new Project
            {
                Name = projectName,
                Description = $"Registered by Sales from a won opportunity. Interested scope: {lead.InterestedModules ?? "Full Suite"}",
                Status = ProjectStatus.Active,
                StartDate = now,
                SupportWindowMonths = request.SupportWindowMonths > 0 ? request.SupportWindowMonths : 12,
                ContactPersonName = lead.FullName.Trim(),
                ContactPersonPhone = lead.PhoneNumber.Trim(),
                CreatedAt = now
            };
            _context.Projects.Add(project);

            // A new project gets the modules the customer asked for, or the core suite.
            var moduleNames = (lead.InterestedModules ?? string.Empty)
                .Split(new[] { ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(m => m.Trim())
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct()
                .ToList();
            if (moduleNames.Count == 0)
            {
                moduleNames.Add("Core DAFTECH Enterprise Suite");
            }

            foreach (var moduleName in moduleNames)
            {
                _context.ProjectModules.Add(new ProjectModule
                {
                    ProjectId = project.Id,
                    Name = moduleName,
                    Version = "v2.0",
                    Description = "Active deployment module",
                    ContactPersonName = lead.FullName.Trim(),
                    ContactPersonPhone = lead.PhoneNumber.Trim(),
                    CreatedAt = now
                });
                moduleCount++;
            }
        }

        _context.OrganizationProjects.Add(new OrganizationProject
        {
            OrganizationId = organization.Id,
            ProjectId = project.Id,
            AddedAt = now
        });
        _context.OrganizationContracts.Add(OrganizationContractRules.Create(
            organization.Id,
            project.Id,
            request.ContractStartDate,
            request.ContractEndDate,
            contractDocument));

        // 3. The customer's contact for this project.
        var contactPerson = new ContactPerson
        {
            OrganizationId = organization.Id,
            ProjectId = project.Id,
            FullName = lead.FullName.Trim(),
            Phone = lead.PhoneNumber.Trim(),
            Email = lead.Email.Trim(),
            JobTitle = "Primary Contact / Decision Maker",
            IsPrimary = !isExistingCustomer,
            IsActive = true,
            CreatedAt = now
        };
        _context.ContactPersons.Add(contactPerson);

        // 4. Optional first support specialist for the project.
        if (!string.IsNullOrWhiteSpace(request.PrimarySupportSpecialistUserId))
        {
            var alreadyAssigned = await _context.SupportAssignments.AnyAsync(assignment =>
                assignment.UserId == request.PrimarySupportSpecialistUserId &&
                assignment.ProjectId == project.Id &&
                assignment.ProjectModuleId == null);
            if (!alreadyAssigned)
            {
                _context.SupportAssignments.Add(new SupportAssignment
                {
                    UserId = request.PrimarySupportSpecialistUserId,
                    ProjectId = project.Id,
                    DailyTouchpointTarget = 1,
                    CreatedAt = now
                });
            }
        }

        // 5. Hand the customer over to Customer Relations, and to Social Media when the customer agreed.
        var startDate = request.ContractStartDate > today ? request.ContractStartDate : today;
        var account = await _context.ClientAccounts
            .FirstOrDefaultAsync(a => a.OrganizationId == organization.Id && a.ProjectId == project.Id);
        if (account == null)
        {
            account = new ClientAccount { OrganizationId = organization.Id, ProjectId = project.Id, CreatedAt = now };
            _context.ClientAccounts.Add(account);
        }
        account.IsActive = true;
        account.SourceLeadId = lead.Id;
        account.RelationshipManagerUserId = string.IsNullOrWhiteSpace(request.RelationshipManagerUserId)
            ? account.RelationshipManagerUserId
            : request.RelationshipManagerUserId;
        account.NextFollowUpDate = startDate.AddDays(14);
        if (request.CustomerAgreedToShowcase && account.PromotionStatus == PromotionStatus.NotRequested)
        {
            account.PromotionStatus = PromotionStatus.Requested;
            account.PromotionUpdatedAt = now;
        }

        // 6. Close the lead.
        lead.Stage = LeadStage.Won;
        lead.ConvertedOrganizationId = organization.Id;
        lead.ConvertedDate = now;
        lead.UpdatedAt = now;

        await AddOrganizationContractNotificationsAsync(organization, request);

        // Single atomic commit for the whole onboarding.
        await _context.SaveChangesAsync();

        await NotifyHandoverAsync(account, organization.Name, project.Name);

        return new ConvertLeadResultDto
        {
            OrganizationId = organization.Id,
            OrganizationName = organization.Name,
            ProjectId = project.Id,
            ProjectName = project.Name,
            ContactPersonId = contactPerson.Id,
            ContactPersonName = contactPerson.FullName,
            ModulesProvisionedCount = moduleCount,
            IsExistingCustomer = isExistingCustomer,
            ClientAccountId = account.Id,
            Message = isExistingCustomer
                ? $"'{project.Name}' was added to existing customer '{organization.Name}' with support coverage from {request.ContractStartDate:yyyy-MM-dd} to {request.ContractEndDate:yyyy-MM-dd}."
                : $"Opportunity converted to new customer '{organization.Name}' with support coverage from {request.ContractStartDate:yyyy-MM-dd} to {request.ContractEndDate:yyyy-MM-dd}."
        };
    }

    public async Task<List<HandoverStaffDto>> GetHandoverStaffAsync()
    {
        return await _context.Users
            .AsNoTracking()
            .Where(u => u.IsActive &&
                (u.Role == UserRole.CustomerRelations || u.Role == UserRole.SupportAgent || u.Role == UserRole.SupportHead))
            .OrderBy(u => u.Role)
            .ThenBy(u => u.FullName)
            .Select(u => new HandoverStaffDto { Id = u.Id, FullName = u.FullName, Role = u.Role })
            .ToListAsync();
    }

    private async Task NotifyHandoverAsync(ClientAccount account, string organizationName, string projectName)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(account.RelationshipManagerUserId))
            {
                await _notificationService.CreateNotificationAsync(
                    account.RelationshipManagerUserId,
                    "New Customer Handed Over",
                    $"'{organizationName}' now uses '{projectName}'. Please follow up by {account.NextFollowUpDate:yyyy-MM-dd}.",
                    "ClientAccountHandover",
                    account.Id.ToString());
            }
            else
            {
                await _notificationService.CreateNotificationForRoleAsync(
                    UserRole.MarketingHead,
                    "Customer Needs a Relationship Manager",
                    $"'{organizationName}' now uses '{projectName}'. Assign a Customer Relations officer to follow up.",
                    "ClientAccountHandover",
                    account.Id.ToString());
            }

            if (account.PromotionStatus == PromotionStatus.Requested)
            {
                await _notificationService.CreateNotificationForRoleAsync(
                    UserRole.SocialMedia,
                    "New Customer Showcase",
                    $"'{organizationName}' agreed to be featured with '{projectName}'.",
                    "ClientShowcase",
                    account.Id.ToString());
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send handover notifications for client account {AccountId}", account.Id);
        }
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

        // Sales wins new business; Customer Relations looks after customers once they have signed.
        if (assignee == null || !assignee.IsActive || assignee.Role != UserRole.Sales)
        {
            throw new BadRequestException("Leads can only be assigned to an active Sales user.");
        }
    }

    /// <summary>
    /// Links a lead to an existing customer and/or a catalog project. Sales only sells a project
    /// to an organization that does not already use it; anything after that is Customer Relations' job.
    /// </summary>
    private async Task ApplyOpportunityTargetAsync(Lead lead, Guid? existingOrganizationId, Guid? projectId)
    {
        if (existingOrganizationId.HasValue)
        {
            var organizationName = await _context.Organizations
                .IgnoreQueryFilters()
                .Where(o => o.Id == existingOrganizationId.Value)
                .Select(o => o.Name)
                .FirstOrDefaultAsync()
                ?? throw new BadRequestException("The selected customer organization was not found.");
            lead.OrganizationName = organizationName;
        }

        if (projectId.HasValue)
        {
            var projectExists = await _context.Projects.AnyAsync(p => p.Id == projectId.Value);
            if (!projectExists)
                throw new BadRequestException("The selected project was not found.");

            if (existingOrganizationId.HasValue)
                await EnsureOrganizationDoesNotUseProjectAsync(existingOrganizationId.Value, projectId.Value);
        }

        lead.ExistingOrganizationId = existingOrganizationId;
        lead.ProjectId = projectId;
    }

    private async Task EnsureOrganizationDoesNotUseProjectAsync(Guid organizationId, Guid projectId)
    {
        var alreadyUses = await _context.OrganizationProjects
            .AnyAsync(link => link.OrganizationId == organizationId && link.ProjectId == projectId);
        if (!alreadyUses)
            return;

        var organizationName = await _context.Organizations.IgnoreQueryFilters()
            .Where(o => o.Id == organizationId).Select(o => o.Name).FirstOrDefaultAsync();
        var projectName = await _context.Projects.IgnoreQueryFilters()
            .Where(p => p.Id == projectId).Select(p => p.Name).FirstOrDefaultAsync();
        throw new BadRequestException(
            $"'{organizationName}' already uses '{projectName}'. Following up on a project a customer already has is Customer Relations' job, not a new sale.");
    }

    /// <summary>A new-organization lead must not duplicate a customer we already have.</summary>
    private async Task EnsureNotAnExistingCustomerAsync(string organizationName)
    {
        var name = organizationName.Trim().ToLower();
        var exists = await _context.Organizations
            .IgnoreQueryFilters()
            .AnyAsync(o => o.Name.ToLower() == name);
        if (exists)
        {
            throw new BadRequestException(
                $"'{organizationName.Trim()}' is already a customer. Choose it as an existing organization so the new project is added to it.");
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
            CreatedAt = l.CreatedAt,
            ExistingOrganizationId = l.ExistingOrganizationId,
            ProjectId = l.ProjectId,
            ProjectName = l.Project?.Name
        };
    }
}
