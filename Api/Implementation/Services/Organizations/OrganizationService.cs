using Implementation.Datas;
using Implementation.DTO.Common;
using Implementation.DTO.Organizations;
using Implementation.DTO.Projects;
using Implementation.Exceptions;
using Implementation.Helpers;
using Implementation.Interfaces.Organizations;
using Implementation.Services.Configuration;
using Infrustructure.Enums;
using Infrustructure.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Implementation.Services.Organizations;

public class OrganizationService : IOrganizationService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<OrganizationService> _logger;

    public OrganizationService(
        ApplicationDbContext dbContext,
        ILogger<OrganizationService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<PagedResult<OrganizationSummaryDto>> GetOrganizationsAsync(OrganizationFilterRequest filter)
    {
        var query = _dbContext.Organizations.AsNoTracking();

        // Search Term Filter
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var search = filter.SearchTerm.Trim().ToLower();
            query = query.Where(o => o.Name.ToLower().Contains(search) ||
                                     (o.Email != null && o.Email.ToLower().Contains(search)) ||
                                     (o.Phone != null && o.Phone.Contains(search)));
        }

        // Active Status Filter
        if (filter.IsActive.HasValue)
        {
            query = query.Where(o => o.IsActive == filter.IsActive.Value);
        }

        // Sorting
        query = filter.SortBy?.ToLower() switch
        {
            "name" => filter.IsDescending ? query.OrderByDescending(o => o.Name) : query.OrderBy(o => o.Name),
            "createdat" => filter.IsDescending ? query.OrderByDescending(o => o.CreatedAt) : query.OrderBy(o => o.CreatedAt),
            _ => query.OrderByDescending(o => o.CreatedAt)
        };

        var safePageNumber = filter.PageNumber < 1 ? 1 : filter.PageNumber;
        var safePageSize = filter.PageSize < 1 ? 10 : (filter.PageSize > 100 ? 100 : filter.PageSize);

        var totalCount = await query.CountAsync();
        var pagedItems = await query
            .Skip((safePageNumber - 1) * safePageSize)
            .Take(safePageSize)
            .Select(o => new OrganizationSummaryDto
            {
                Id = o.Id,
                Name = o.Name,
                IsActive = o.IsActive,
                Email = o.Email,
                Phone = o.Phone,
                Address = o.Address,
                ProjectCount = o.Projects.Count,
                ProjectIds = o.Projects.Select(project => project.Id).ToList(),
                ServiceCatalogItemIds = o.ServiceSubscriptions.Select(subscription => subscription.ServiceCatalogItemId).ToList(),
                ServiceNames = o.ServiceSubscriptions.Select(subscription => subscription.ServiceCatalogItem.Name).ToList(),
                CurrentContractId = o.Contracts
                    .OrderByDescending(contract => contract.Status == OrganizationContractStatus.Current ? 1 : 0)
                    .ThenBy(contract => contract.EndDate)
                    .Select(contract => (Guid?)contract.Id)
                    .FirstOrDefault(),
                ContractStartDate = o.Contracts
                    .OrderByDescending(contract => contract.Status == OrganizationContractStatus.Current ? 1 : 0)
                    .ThenBy(contract => contract.EndDate)
                    .Select(contract => (DateOnly?)contract.StartDate)
                    .FirstOrDefault(),
                ContractEndDate = o.Contracts
                    .OrderByDescending(contract => contract.Status == OrganizationContractStatus.Current ? 1 : 0)
                    .ThenBy(contract => contract.EndDate)
                    .Select(contract => (DateOnly?)contract.EndDate)
                    .FirstOrDefault(),
                ContractFileName = o.Contracts
                    .OrderByDescending(contract => contract.Status == OrganizationContractStatus.Current ? 1 : 0)
                    .ThenBy(contract => contract.EndDate)
                    .Select(contract => contract.DocumentFileName)
                    .FirstOrDefault(),
                ContractStatus = o.Contracts
                    .OrderByDescending(contract => contract.Status == OrganizationContractStatus.Current ? 1 : 0)
                    .ThenBy(contract => contract.EndDate)
                    .Select(contract => (OrganizationContractStatus?)contract.Status)
                    .FirstOrDefault(),
                ContractCount = o.Contracts.Count(contract => contract.Status == OrganizationContractStatus.Current),
                CreatedAt = o.CreatedAt,
                UpdatedAt = o.UpdatedAt
            })
            .ToListAsync();

        return new PagedResult<OrganizationSummaryDto>
        {
            Items = pagedItems,
            TotalCount = totalCount,
            PageNumber = safePageNumber,
            PageSize = safePageSize
        };
    }

    public async Task<OrganizationDetailsDto> GetOrganizationByIdAsync(Guid id)
    {
        var org = await _dbContext.Organizations
            .AsNoTracking()
            .Include(o => o.Projects)
                .ThenInclude(project => project.ProjectModules)
            .Include(o => o.ServiceSubscriptions)
                .ThenInclude(subscription => subscription.ServiceCatalogItem)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (org == null)
        {
            throw new NotFoundException("Organization", id);
        }

        var contracts = await _dbContext.OrganizationContracts
            .AsNoTracking()
            .Where(contract => contract.OrganizationId == id)
            .OrderByDescending(contract => contract.CreatedAt)
            .ToListAsync();

        var contractHistoryByProject = contracts
            .GroupBy(contract => contract.ProjectId)
            .ToDictionary(group => group.Key, group => group.ToList());

        var projectContracts = org.Projects
            .OrderBy(project => project.Name)
            .Select(project =>
            {
                contractHistoryByProject.TryGetValue(project.Id, out var history);
                var latest = history?.FirstOrDefault();
                return new ProjectContractDto
                {
                    ProjectId = project.Id,
                    ProjectName = project.Name,
                    CurrentContractId = latest?.Id,
                    StartDate = latest?.StartDate,
                    EndDate = latest?.EndDate,
                    DocumentFileName = latest?.DocumentFileName,
                    Status = latest?.Status
                };
            })
            .ToList();

        var nearestContract = contracts
            .Where(contract => contract.Status == OrganizationContractStatus.Current)
            .OrderBy(contract => contract.EndDate)
            .FirstOrDefault()
            ?? contracts.FirstOrDefault();

        return new OrganizationDetailsDto
        {
            Id = org.Id,
            Name = org.Name,
            IsActive = org.IsActive,
            Email = org.Email,
            Phone = org.Phone,
            Address = org.Address,
            ProjectCount = org.Projects.Count,
            ProjectIds = org.Projects.Select(project => project.Id).ToList(),
            ServiceCatalogItemIds = org.ServiceSubscriptions.Select(subscription => subscription.ServiceCatalogItemId).ToList(),
            ServiceNames = org.ServiceSubscriptions.Select(subscription => subscription.ServiceCatalogItem.Name).ToList(),
            CurrentContractId = nearestContract?.Id,
            ContractStartDate = nearestContract?.StartDate,
            ContractEndDate = nearestContract?.EndDate,
            ContractFileName = nearestContract?.DocumentFileName,
            ContractStatus = nearestContract?.Status,
            ContractCount = contracts.Count(contract => contract.Status == OrganizationContractStatus.Current),
            CreatedAt = org.CreatedAt,
            UpdatedAt = org.UpdatedAt,
            ProjectContracts = projectContracts,
            Projects = org.Projects.Select(p => new ProjectSummaryDto
            {
                Id = p.Id,
                OrganizationId = org.Id,
                OrganizationName = org.Name,
                OrganizationIds = new List<Guid> { org.Id },
                OrganizationNames = new List<string> { org.Name },
                Name = p.Name,
                Description = p.Description,
                Status = p.Status,
                StartDate = p.StartDate,
                EndDate = p.EndDate,
                ModuleCount = p.ProjectModules.Count,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt
            }).ToList()
        };
    }

    public async Task<OrganizationDetailsDto> CreateOrganizationWithContractAsync(
        CreateOrganizationDto dto,
        IReadOnlyList<ProjectContractRequest> contracts)
    {
        if (contracts == null || contracts.Count == 0)
        {
            // Registration without projects is allowed; projects and contracts can be linked later.
            contracts = Array.Empty<ProjectContractRequest>();
        }

        var contractProjectIds = contracts.Select(contract => contract.ProjectId).ToList();
        if (contractProjectIds.Distinct().Count() != contractProjectIds.Count)
        {
            throw new BadRequestException("Each project can only have one contract during registration.");
        }

        var selectedProjectIds = (dto.ProjectIds ?? new List<Guid>()).Distinct().ToList();
        if (selectedProjectIds.Count == 0)
        {
            selectedProjectIds = contractProjectIds;
        }

        if (!selectedProjectIds.OrderBy(id => id).SequenceEqual(contractProjectIds.OrderBy(id => id)))
        {
            throw new BadRequestException("Every selected project must have exactly one contract.");
        }

        var existingProjectIds = await _dbContext.Projects
            .Where(project => selectedProjectIds.Contains(project.Id))
            .Select(project => project.Id)
            .ToListAsync();
        if (existingProjectIds.Count != selectedProjectIds.Count)
        {
            throw new BadRequestException("One or more selected projects no longer exist. Create projects first, then register the organization.");
        }

        foreach (var contract in contracts)
        {
            OrganizationContractRules.ValidateDates(contract.StartDate, contract.EndDate);
            OrganizationContractRules.ValidateDocument(contract.Document);
        }

        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = dto.Name.Trim(),
            IsActive = dto.IsActive,
            Email = dto.Email?.Trim(),
            Phone = dto.Phone?.Trim(),
            Address = dto.Address?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Organizations.Add(organization);

        foreach (var projectId in selectedProjectIds)
        {
            _dbContext.OrganizationProjects.Add(new OrganizationProject
            {
                OrganizationId = organization.Id,
                ProjectId = projectId,
                AddedAt = DateTime.UtcNow
            });
        }

        await SyncProjectContactsForOrganizationAsync(organization.Id, selectedProjectIds);

        if (dto.ServiceCatalogItemIds is { Count: > 0 })
        {
            await SetServiceSubscriptionsAsync(organization.Id, dto.ServiceCatalogItemIds);
        }

        foreach (var contract in contracts)
        {
            _dbContext.OrganizationContracts.Add(OrganizationContractRules.Create(
                organization.Id,
                contract.ProjectId,
                contract.StartDate,
                contract.EndDate,
                contract.Document));
        }

        if (contracts.Count > 0)
        {
            var coverageStart = contracts.Min(contract => contract.StartDate);
            var coverageEnd = contracts.Max(contract => contract.EndDate);
            await AddOrganizationNotificationsAsync(
                organization.Id,
                new[] { UserRole.SupportHead, UserRole.MarketingHead },
                "New Customer Contracts",
                $"'{organization.Name}' was registered with {contracts.Count} project contract(s) covering {coverageStart:yyyy-MM-dd} to {coverageEnd:yyyy-MM-dd}.",
                "ContractCreated");
        }
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation(
            "Created organization {OrganizationId} with {ContractCount} project contracts.",
            organization.Id,
            contracts.Count);

        return await GetOrganizationByIdAsync(organization.Id);
    }

    public async Task<OrganizationDetailsDto> UpdateOrganizationAsync(Guid id, UpdateOrganizationDto dto)
    {
        var organization = await _dbContext.Organizations.FirstOrDefaultAsync(o => o.Id == id);
        if (organization == null)
        {
            throw new NotFoundException("Organization", id);
        }

        organization.Name = dto.Name.Trim();
        organization.IsActive = dto.IsActive;
        organization.Email = dto.Email?.Trim();
        organization.Phone = dto.Phone?.Trim();
        organization.Address = dto.Address?.Trim();
        organization.UpdatedAt = DateTime.UtcNow;

        if (dto.ServiceCatalogItemIds != null)
        {
            await SetServiceSubscriptionsAsync(organization.Id, dto.ServiceCatalogItemIds);
        }

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Updated Organization {OrgName} with ID {OrgId}", organization.Name, organization.Id);

        return await GetOrganizationByIdAsync(organization.Id);
    }

    public async Task<OrganizationDetailsDto> AddOrganizationProjectAsync(
        Guid organizationId,
        Guid projectId,
        RenewOrganizationContractDto dto,
        ContractDocumentData document)
    {
        OrganizationContractRules.ValidateDates(dto.ContractStartDate, dto.ContractEndDate);
        OrganizationContractRules.ValidateDocument(document);

        var organization = await _dbContext.Organizations.FirstOrDefaultAsync(candidate => candidate.Id == organizationId)
            ?? throw new NotFoundException("Organization", organizationId);
        var project = await _dbContext.Projects.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == projectId)
            ?? throw new NotFoundException("Project", projectId);

        var alreadyLinked = await _dbContext.OrganizationProjects
            .AnyAsync(link => link.OrganizationId == organizationId && link.ProjectId == projectId);
        if (alreadyLinked)
        {
            throw new BadRequestException("This project is already linked to the organization. Renew its contract instead.");
        }

        _dbContext.OrganizationProjects.Add(new OrganizationProject
        {
            OrganizationId = organizationId,
            ProjectId = projectId,
            AddedAt = DateTime.UtcNow
        });
        await SyncProjectContactsForOrganizationAsync(organizationId, new[] { projectId });

        _dbContext.OrganizationContracts.Add(OrganizationContractRules.Create(
            organizationId,
            projectId,
            dto.ContractStartDate,
            dto.ContractEndDate,
            document));

        organization.UpdatedAt = DateTime.UtcNow;

        await AddOrganizationNotificationsAsync(
            organizationId,
            new[] { UserRole.SupportHead, UserRole.MarketingHead },
            "Project Contract Added",
            $"'{project.Name}' was added to '{organization.Name}' with support coverage from {dto.ContractStartDate:yyyy-MM-dd} to {dto.ContractEndDate:yyyy-MM-dd}.",
            "ContractCreated");
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation(
            "Added project {ProjectId} with a contract to organization {OrganizationId}.",
            projectId,
            organizationId);

        return await GetOrganizationByIdAsync(organizationId);
    }

    public async Task RemoveOrganizationProjectAsync(Guid organizationId, Guid projectId)
    {
        var organization = await _dbContext.Organizations.FirstOrDefaultAsync(candidate => candidate.Id == organizationId)
            ?? throw new NotFoundException("Organization", organizationId);

        var link = await _dbContext.OrganizationProjects
            .FirstOrDefaultAsync(candidate => candidate.OrganizationId == organizationId && candidate.ProjectId == projectId)
            ?? throw new NotFoundException("Organization project", projectId);

        // The link is current state; the contracts are retained as a soft-deleted audit trail.
        _dbContext.OrganizationProjects.Remove(link);

        var contracts = await _dbContext.OrganizationContracts
            .Where(contract => contract.OrganizationId == organizationId && contract.ProjectId == projectId)
            .ToListAsync();
        foreach (var contract in contracts)
        {
            contract.IsActive = false;
            contract.UpdatedAt = DateTime.UtcNow;
        }

        var contacts = await _dbContext.ContactPersons
            .Where(contact => contact.OrganizationId == organizationId &&
                              contact.ProjectId == projectId &&
                              contact.IsActive)
            .ToListAsync();
        foreach (var contact in contacts)
        {
            contact.IsActive = false;
            contact.UpdatedAt = DateTime.UtcNow;
        }

        organization.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation(
            "Removed project {ProjectId} from organization {OrganizationId}; contracts were deactivated.",
            projectId,
            organizationId);
    }

    public async Task<OrganizationContractDto> RenewContractAsync(
        Guid organizationId,
        Guid projectId,
        RenewOrganizationContractDto dto,
        ContractDocumentData document)
    {
        OrganizationContractRules.ValidateDates(dto.ContractStartDate, dto.ContractEndDate);
        OrganizationContractRules.ValidateDocument(document);

        var organization = await _dbContext.Organizations.FirstOrDefaultAsync(candidate => candidate.Id == organizationId)
            ?? throw new NotFoundException("Organization", organizationId);
        var project = await _dbContext.Projects.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == projectId)
            ?? throw new NotFoundException("Project", projectId);

        var isLinked = await _dbContext.OrganizationProjects
            .AnyAsync(link => link.OrganizationId == organizationId && link.ProjectId == projectId);
        if (!isLinked)
        {
            throw new BadRequestException("This project is not linked to the organization.");
        }

        // M6: a renewal that starts in the future must not cut the coverage the customer has today.
        // It is stored as Scheduled, and the lifecycle worker swaps it in on its start date.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startsLater = dto.ContractStartDate > today;

        var newContract = OrganizationContractRules.Create(
            organizationId,
            projectId,
            dto.ContractStartDate,
            dto.ContractEndDate,
            document);

        if (startsLater)
        {
            // Only one pending renewal per project: a newer one replaces the older pending one.
            var pending = await _dbContext.OrganizationContracts
                .Where(contract =>
                    contract.OrganizationId == organizationId &&
                    contract.ProjectId == projectId &&
                    contract.Status == OrganizationContractStatus.Scheduled)
                .ToListAsync();
            foreach (var pendingContract in pending)
            {
                pendingContract.Status = OrganizationContractStatus.Renewed;
            }

            newContract.Status = OrganizationContractStatus.Scheduled;
        }
        else
        {
            var currentContracts = await _dbContext.OrganizationContracts
                .Where(contract =>
                    contract.OrganizationId == organizationId &&
                    contract.ProjectId == projectId &&
                    (contract.Status == OrganizationContractStatus.Current ||
                     contract.Status == OrganizationContractStatus.Scheduled))
                .ToListAsync();
            foreach (var existingContract in currentContracts)
            {
                existingContract.Status = OrganizationContractStatus.Renewed;
            }
        }

        _dbContext.OrganizationContracts.Add(newContract);

        organization.UpdatedAt = DateTime.UtcNow;

        await AddOrganizationNotificationsAsync(
            organizationId,
            new[] { UserRole.SupportHead, UserRole.MarketingHead },
            "Project Contract Renewed",
            $"'{project.Name}' at '{organization.Name}' has new support coverage from {dto.ContractStartDate:yyyy-MM-dd} to {dto.ContractEndDate:yyyy-MM-dd}.",
            "ContractRenewed");
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation(
            "Renewed contract for project {ProjectId} of organization {OrganizationId} through {ContractEndDate}.",
            projectId,
            organizationId,
            dto.ContractEndDate);

        return new OrganizationContractDto
        {
            Id = newContract.Id,
            ProjectId = projectId,
            ProjectName = project.Name,
            StartDate = newContract.StartDate,
            EndDate = newContract.EndDate,
            DocumentFileName = newContract.DocumentFileName,
            Status = newContract.Status.ToString()
        };
    }

    public async Task<ContractDocumentDto> GetContractDocumentAsync(Guid organizationId, Guid contractId)
    {
        var contract = await _dbContext.OrganizationContracts
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate =>
                candidate.Id == contractId &&
                candidate.OrganizationId == organizationId);

        if (contract == null)
        {
            throw new NotFoundException("Organization contract", contractId);
        }

        return new ContractDocumentDto
        {
            ContractId = contract.Id,
            StartDate = contract.StartDate,
            EndDate = contract.EndDate,
            FileName = contract.DocumentFileName,
            ContentType = contract.DocumentContentType,
            Content = contract.DocumentData
        };
    }

    public async Task<IReadOnlyList<ServiceCatalogItemDto>> GetServiceCatalogAsync(bool includeInactive = false)
    {
        var query = _dbContext.ServiceCatalogItems.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(item => item.IsActive);
        }

        return await query
            .OrderBy(item => item.Name)
            .Select(item => new ServiceCatalogItemDto
            {
                Id = item.Id,
                Name = item.Name,
                Description = item.Description,
                IsActive = item.IsActive
            })
            .ToListAsync();
    }

    public async Task<ServiceCatalogItemDto> CreateServiceCatalogItemAsync(CreateServiceCatalogItemDto dto)
    {
        var name = dto.Name.Trim();
        if (await _dbContext.ServiceCatalogItems.AnyAsync(item => item.Name.ToLower() == name.ToLower()))
        {
            throw new BadRequestException("A service catalog item with this name already exists.");
        }

        var item = new ServiceCatalogItem
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = dto.Description?.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.ServiceCatalogItems.Add(item);
        await _dbContext.SaveChangesAsync();
        return MapCatalogItem(item);
    }

    public async Task<ServiceCatalogItemDto> UpdateServiceCatalogItemAsync(Guid id, UpdateServiceCatalogItemDto dto)
    {
        var item = await _dbContext.ServiceCatalogItems.FirstOrDefaultAsync(candidate => candidate.Id == id)
            ?? throw new NotFoundException("Service catalog item", id);

        var name = dto.Name.Trim();
        if (await _dbContext.ServiceCatalogItems.AnyAsync(candidate =>
                candidate.Id != id && candidate.Name.ToLower() == name.ToLower()))
        {
            throw new BadRequestException("A service catalog item with this name already exists.");
        }

        item.Name = name;
        item.Description = dto.Description?.Trim();
        item.IsActive = dto.IsActive;
        item.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync();
        return MapCatalogItem(item);
    }

    public async Task ProcessContractLifecycleAsync()
    {
        var settings = await _dbContext.SystemSettings
            .AsNoTracking()
            .Where(setting => setting.Key == ConfigurationService.ContractRenewalNoticeDaysKey ||
                              setting.Key == ConfigurationService.RenewalRemindersEnabledKey ||
                              setting.Key == ConfigurationService.NotifyAdminsOnContractEventsKey)
            .ToListAsync();
        var noticeDays = int.TryParse(
            settings.FirstOrDefault(s => s.Key == ConfigurationService.ContractRenewalNoticeDaysKey)?.Value,
            out var configuredDays)
            ? Math.Clamp(configuredDays, 0, 3650)
            : 30;
        var remindersEnabled = !bool.TryParse(
            settings.FirstOrDefault(s => s.Key == ConfigurationService.RenewalRemindersEnabledKey)?.Value,
            out var remindersValue) || remindersValue;
        var notifyAdmins = bool.TryParse(
            settings.FirstOrDefault(s => s.Key == ConfigurationService.NotifyAdminsOnContractEventsKey)?.Value,
            out var notifyAdminsValue) && notifyAdminsValue;

        var recipients = notifyAdmins
            ? new[] { UserRole.SupportHead, UserRole.MarketingHead, UserRole.Admin }
            : new[] { UserRole.SupportHead, UserRole.MarketingHead };

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var now = DateTime.UtcNow;

        // M6: renewals whose start date has arrived become Current and retire the contract they replace.
        var startingContracts = await _dbContext.OrganizationContracts
            .Where(contract => contract.Status == OrganizationContractStatus.Scheduled && contract.StartDate <= today)
            .ToListAsync();
        foreach (var starting in startingContracts)
        {
            var replaced = await _dbContext.OrganizationContracts
                .Where(contract =>
                    contract.OrganizationId == starting.OrganizationId &&
                    contract.ProjectId == starting.ProjectId &&
                    contract.Status == OrganizationContractStatus.Current &&
                    contract.Id != starting.Id)
                .ToListAsync();
            foreach (var old in replaced)
            {
                old.Status = OrganizationContractStatus.Renewed;
            }
            starting.Status = OrganizationContractStatus.Current;
        }

        var expiredContracts = await _dbContext.OrganizationContracts
            .Include(contract => contract.Organization)
            .Include(contract => contract.Project)
            .Where(contract => contract.Status == OrganizationContractStatus.Current && contract.EndDate < today)
            .ToListAsync();

        foreach (var contract in expiredContracts)
        {
            contract.Status = OrganizationContractStatus.Expired;
            contract.Organization.UpdatedAt = now;
            await AddOrganizationNotificationsAsync(
                contract.OrganizationId,
                recipients,
                "Project Contract Expired",
                $"Support coverage for '{contract.Project.Name}' at '{contract.Organization.Name}' ended on {contract.EndDate:yyyy-MM-dd}.",
                "ContractExpired");
        }

        var contractsNeedingNotice = new List<OrganizationContract>();
        if (remindersEnabled)
        {
            var noticeDate = today.AddDays(noticeDays);
            contractsNeedingNotice = await _dbContext.OrganizationContracts
                .Include(contract => contract.Organization)
                .Include(contract => contract.Project)
                .Where(contract =>
                    contract.Status == OrganizationContractStatus.Current &&
                    contract.RenewalNoticeSentAt == null &&
                    contract.EndDate >= today &&
                    contract.EndDate <= noticeDate)
                .ToListAsync();
        }

        foreach (var contract in contractsNeedingNotice)
        {
            contract.RenewalNoticeSentAt = now;
            var daysRemaining = contract.EndDate.DayNumber - today.DayNumber;
            await AddOrganizationNotificationsAsync(
                contract.OrganizationId,
                recipients,
                "Project Contract Renewal Decision Needed",
                $"'{contract.Project.Name}' at '{contract.Organization.Name}' ends on {contract.EndDate:yyyy-MM-dd} ({daysRemaining} days remaining). Coordinate renewal or allow coverage to expire.",
                "ContractRenewalDue");
        }

        if (startingContracts.Count > 0 || expiredContracts.Count > 0 || contractsNeedingNotice.Count > 0)
        {
            await _dbContext.SaveChangesAsync();
            _logger.LogInformation(
                "Processed contract lifecycle: {ExpiredCount} expired, {NoticeCount} renewal notices sent.",
                expiredContracts.Count,
                contractsNeedingNotice.Count);
        }
    }

    private async Task SyncProjectContactsForOrganizationAsync(
        Guid organizationId,
        IReadOnlyCollection<Guid> projectIds)
    {
        if (projectIds.Count == 0)
        {
            return;
        }

        var projects = await _dbContext.Projects
            .AsNoTracking()
            .Include(project => project.ProjectModules)
            .Where(project => projectIds.Contains(project.Id))
            .ToListAsync();

        var existingContacts = await _dbContext.ContactPersons
            .Where(contact => contact.OrganizationId == organizationId &&
                              contact.ProjectId != null &&
                              projectIds.Contains(contact.ProjectId.Value))
            .Select(contact => new { contact.ProjectId, contact.ProjectModuleId, contact.IsPrimary })
            .ToListAsync();
        var existingKeys = existingContacts
            .Select(contact => (contact.ProjectId, contact.ProjectModuleId, contact.IsPrimary))
            .ToHashSet();

        foreach (var project in projects)
        {
            AddContactIfMissing(organizationId, project.Id, null,
                project.ContactPersonName, project.ContactPersonPhone, true, existingKeys);
            AddContactIfMissing(organizationId, project.Id, null,
                project.SecondaryContactPersonName, project.SecondaryContactPersonPhone, false, existingKeys);

            foreach (var module in project.ProjectModules)
            {
                AddContactIfMissing(organizationId, project.Id, module.Id,
                    module.ContactPersonName, module.ContactPersonPhone, true, existingKeys);
                AddContactIfMissing(organizationId, project.Id, module.Id,
                    module.SecondaryContactPersonName, module.SecondaryContactPersonPhone, false, existingKeys);
            }
        }
    }

    private void AddContactIfMissing(
        Guid organizationId,
        Guid projectId,
        Guid? projectModuleId,
        string? name,
        string? phone,
        bool isPrimary,
        HashSet<(Guid?, Guid?, bool)> existingKeys)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone))
        {
            return;
        }

        var key = ((Guid?)projectId, projectModuleId, isPrimary);
        if (!existingKeys.Add(key))
        {
            return;
        }

        _dbContext.ContactPersons.Add(new ContactPerson
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            ProjectId = projectId,
            ProjectModuleId = projectModuleId,
            FullName = name.Trim(),
            Phone = phone.Trim(),
            IsPrimary = isPrimary,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });
    }

    private async Task SetServiceSubscriptionsAsync(Guid organizationId, IEnumerable<Guid>? serviceCatalogItemIds)
    {
        var requestedIds = serviceCatalogItemIds?.Distinct().ToList() ?? new List<Guid>();
        var existingItemIds = await _dbContext.OrganizationServiceSubscriptions
            .Where(subscription => subscription.OrganizationId == organizationId)
            .Select(subscription => subscription.ServiceCatalogItemId)
            .ToListAsync();
        var activeItems = await _dbContext.ServiceCatalogItems
            .Where(item => requestedIds.Contains(item.Id) &&
                           (item.IsActive || existingItemIds.Contains(item.Id)))
            .Select(item => item.Id)
            .ToListAsync();

        if (activeItems.Count != requestedIds.Count)
        {
            throw new BadRequestException("One or more selected services do not exist or are inactive.");
        }

        var existingSubscriptions = await _dbContext.OrganizationServiceSubscriptions
            .Where(subscription => subscription.OrganizationId == organizationId)
            .ToListAsync();
        _dbContext.OrganizationServiceSubscriptions.RemoveRange(existingSubscriptions);
        _dbContext.OrganizationServiceSubscriptions.AddRange(requestedIds.Select(itemId =>
            new OrganizationServiceSubscription
            {
                OrganizationId = organizationId,
                ServiceCatalogItemId = itemId,
                AddedAt = DateTime.UtcNow
            }));
    }

    private async Task AddOrganizationNotificationsAsync(
        Guid organizationId,
        IReadOnlyCollection<UserRole> roles,
        string title,
        string message,
        string type)
    {
        var targetUserIds = await _dbContext.Users
            .AsNoTracking()
            .Where(user => user.IsActive &&
                ((user.Role == UserRole.Customer && user.OrganizationId == organizationId) ||
                 roles.Contains(user.Role)))
            .Select(user => user.Id)
            .Distinct()
            .ToListAsync();

        _dbContext.Notifications.AddRange(targetUserIds.Select(userId => new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = title,
            Message = message,
            Type = type,
            RelatedEntityId = organizationId.ToString(),
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        }));
    }

    private static ServiceCatalogItemDto MapCatalogItem(ServiceCatalogItem item) => new()
    {
        Id = item.Id,
        Name = item.Name,
        Description = item.Description,
        IsActive = item.IsActive
    };

    public async Task DeleteOrganizationAsync(Guid id)
    {
        var organization = await _dbContext.Organizations
            .FirstOrDefaultAsync(o => o.Id == id);

        if (organization == null)
        {
            throw new NotFoundException("Organization", id);
        }

        // Soft delete: the organization and its contracts are retained for audit.
        // Projects are shared, so only the now-deleted organization's links are removed.
        var projectLinks = await _dbContext.OrganizationProjects
            .Where(link => link.OrganizationId == id)
            .ToListAsync();
        _dbContext.OrganizationProjects.RemoveRange(projectLinks);

        var contracts = await _dbContext.OrganizationContracts
            .Where(contract => contract.OrganizationId == id)
            .ToListAsync();
        foreach (var contract in contracts)
        {
            contract.IsActive = false;
            contract.UpdatedAt = DateTime.UtcNow;
        }

        var contacts = await _dbContext.ContactPersons
            .Where(contact => contact.OrganizationId == id && contact.IsActive)
            .ToListAsync();
        foreach (var contact in contacts)
        {
            contact.IsActive = false;
            contact.UpdatedAt = DateTime.UtcNow;
        }

        organization.IsActive = false;
        organization.UpdatedAt = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Deactivated Organization {OrgName} with ID {OrgId}", organization.Name, organization.Id);
    }
}

