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
                    .OrderByDescending(contract => contract.CreatedAt)
                    .Select(contract => (Guid?)contract.Id)
                    .FirstOrDefault(),
                ContractStartDate = o.Contracts
                    .OrderByDescending(contract => contract.CreatedAt)
                    .Select(contract => (DateOnly?)contract.StartDate)
                    .FirstOrDefault(),
                ContractEndDate = o.Contracts
                    .OrderByDescending(contract => contract.CreatedAt)
                    .Select(contract => (DateOnly?)contract.EndDate)
                    .FirstOrDefault(),
                ContractFileName = o.Contracts
                    .OrderByDescending(contract => contract.CreatedAt)
                    .Select(contract => contract.DocumentFileName)
                    .FirstOrDefault(),
                ContractStatus = o.Contracts
                    .OrderByDescending(contract => contract.CreatedAt)
                    .Select(contract => (OrganizationContractStatus?)contract.Status)
                    .FirstOrDefault(),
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

        var currentContract = await _dbContext.OrganizationContracts
            .AsNoTracking()
            .Where(contract => contract.OrganizationId == id)
            .OrderByDescending(contract => contract.CreatedAt)
            .Select(contract => new
            {
                contract.Id,
                contract.StartDate,
                contract.EndDate,
                contract.DocumentFileName,
                contract.Status
            })
            .FirstOrDefaultAsync();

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
            CurrentContractId = currentContract?.Id,
            ContractStartDate = currentContract?.StartDate,
            ContractEndDate = currentContract?.EndDate,
            ContractFileName = currentContract?.DocumentFileName,
            ContractStatus = currentContract?.Status,
            CreatedAt = org.CreatedAt,
            UpdatedAt = org.UpdatedAt,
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
        CreateOrganizationWithContractDto dto,
        ContractDocumentData document)
    {
        OrganizationContractRules.ValidateDates(dto.ContractStartDate, dto.ContractEndDate);
        OrganizationContractRules.ValidateDocument(document);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = dto.Name.Trim(),
            IsActive = dto.IsActive && dto.ContractStartDate <= today && dto.ContractEndDate >= today,
            Email = dto.Email?.Trim(),
            Phone = dto.Phone?.Trim(),
            Address = dto.Address?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Organizations.Add(organization);

        var newProjects = CreateProjectsFromNames(dto.NewProjectNames);
        var requestedProjectIds = (dto.ProjectIds ?? new List<Guid>())
            .Concat(newProjects.Select(project => project.Id))
            .ToList();
        await SetProjectLinksAsync(
            organization.Id,
            requestedProjectIds,
            newProjects.Select(project => project.Id).ToHashSet());

        if (dto.ServiceCatalogItemIds is { Count: > 0 })
        {
            await SetServiceSubscriptionsAsync(organization.Id, dto.ServiceCatalogItemIds);
        }

        _dbContext.OrganizationContracts.Add(
            OrganizationContractRules.Create(organization.Id, dto.ContractStartDate, dto.ContractEndDate, document));
        await AddOrganizationNotificationsAsync(
            organization.Id,
            new[] { UserRole.SupportHead, UserRole.MarketingHead },
            "New Customer Contract",
            $"'{organization.Name}' was registered with support coverage from {dto.ContractStartDate:yyyy-MM-dd} to {dto.ContractEndDate:yyyy-MM-dd}.",
            "ContractCreated");
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation(
            "Created organization {OrganizationId} with contract ending {ContractEndDate}.",
            organization.Id,
            dto.ContractEndDate);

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
        if (dto.IsActive && !organization.IsActive)
        {
            var latestContractEndDate = await _dbContext.OrganizationContracts
                .Where(contract => contract.OrganizationId == id)
                .OrderByDescending(contract => contract.CreatedAt)
                .Select(contract => (DateOnly?)contract.EndDate)
                .FirstOrDefaultAsync();
            if (latestContractEndDate.HasValue &&
                latestContractEndDate.Value < DateOnly.FromDateTime(DateTime.UtcNow))
            {
                throw new BadRequestException("Renew the expired contract before reactivating this organization.");
            }
        }
        organization.IsActive = dto.IsActive;
        organization.Email = dto.Email?.Trim();
        organization.Phone = dto.Phone?.Trim();
        organization.Address = dto.Address?.Trim();
        organization.UpdatedAt = DateTime.UtcNow;

        if (dto.ProjectIds != null || (dto.NewProjectNames != null && dto.NewProjectNames.Count > 0))
        {
            var newProjects = CreateProjectsFromNames(dto.NewProjectNames);
            var requestedProjectIds = dto.ProjectIds;
            if (requestedProjectIds == null)
            {
                requestedProjectIds = await _dbContext.OrganizationProjects
                    .Where(link => link.OrganizationId == organization.Id)
                    .Select(link => link.ProjectId)
                    .ToListAsync();
            }

            var allProjectIds = requestedProjectIds
                .Concat(newProjects.Select(project => project.Id))
                .ToList();
            await SetProjectLinksAsync(
                organization.Id,
                allProjectIds,
                newProjects.Select(project => project.Id).ToHashSet());
        }

        if (dto.ServiceCatalogItemIds != null)
        {
            await SetServiceSubscriptionsAsync(organization.Id, dto.ServiceCatalogItemIds);
        }

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Updated Organization {OrgName} with ID {OrgId}", organization.Name, organization.Id);

        return await GetOrganizationByIdAsync(organization.Id);
    }

    public async Task<OrganizationContractDto> RenewContractAsync(
        Guid organizationId,
        RenewOrganizationContractDto dto,
        ContractDocumentData document)
    {
        OrganizationContractRules.ValidateDates(dto.ContractStartDate, dto.ContractEndDate);
        OrganizationContractRules.ValidateDocument(document);

        var organization = await _dbContext.Organizations
            .Include(candidate => candidate.Contracts)
            .FirstOrDefaultAsync(candidate => candidate.Id == organizationId)
            ?? throw new NotFoundException("Organization", organizationId);

        foreach (var existingContract in organization.Contracts.Where(contract => contract.Status == OrganizationContractStatus.Current))
        {
            existingContract.Status = OrganizationContractStatus.Renewed;
        }

        var newContract = OrganizationContractRules.Create(
            organizationId,
            dto.ContractStartDate,
            dto.ContractEndDate,
            document);
        _dbContext.OrganizationContracts.Add(newContract);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (dto.ContractStartDate <= today && dto.ContractEndDate >= today)
        {
            organization.IsActive = true;
        }
        organization.UpdatedAt = DateTime.UtcNow;

        await AddOrganizationNotificationsAsync(
            organizationId,
            new[] { UserRole.SupportHead, UserRole.MarketingHead },
            "Customer Contract Renewed",
            $"'{organization.Name}' has new support coverage from {dto.ContractStartDate:yyyy-MM-dd} to {dto.ContractEndDate:yyyy-MM-dd}.",
            "ContractRenewed");
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation(
            "Renewed contract for organization {OrganizationId} through {ContractEndDate}.",
            organizationId,
            dto.ContractEndDate);

        return new OrganizationContractDto
        {
            Id = newContract.Id,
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

        var expiredContracts = await _dbContext.OrganizationContracts
            .Include(contract => contract.Organization)
            .Where(contract => contract.Status == OrganizationContractStatus.Current && contract.EndDate < today)
            .ToListAsync();

        foreach (var contract in expiredContracts)
        {
            contract.Status = OrganizationContractStatus.Expired;
            contract.Organization.IsActive = false;
            contract.Organization.UpdatedAt = now;
            await AddOrganizationNotificationsAsync(
                contract.OrganizationId,
                recipients,
                "Customer Contract Expired",
                $"Support coverage for '{contract.Organization.Name}' ended on {contract.EndDate:yyyy-MM-dd}. The organization is now inactive.",
                "ContractExpired");
        }

        var contractsNeedingNotice = new List<OrganizationContract>();
        if (remindersEnabled)
        {
            var noticeDate = today.AddDays(noticeDays);
            contractsNeedingNotice = await _dbContext.OrganizationContracts
                .Include(contract => contract.Organization)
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
                "Customer Contract Renewal Decision Needed",
                $"'{contract.Organization.Name}' support contract ends on {contract.EndDate:yyyy-MM-dd} ({daysRemaining} days remaining). Coordinate renewal or allow coverage to expire.",
                "ContractRenewalDue");
        }

        if (expiredContracts.Count > 0 || contractsNeedingNotice.Count > 0)
        {
            await _dbContext.SaveChangesAsync();
            _logger.LogInformation(
                "Processed contract lifecycle: {ExpiredCount} expired, {NoticeCount} renewal notices sent.",
                expiredContracts.Count,
                contractsNeedingNotice.Count);
        }
    }

    private List<Project> CreateProjectsFromNames(IEnumerable<string>? projectNames)
    {
        var projects = new List<Project>();
        if (projectNames == null)
        {
            return projects;
        }

        foreach (var rawName in projectNames)
        {
            var name = rawName?.Trim();
            if (string.IsNullOrWhiteSpace(name) ||
                projects.Any(project => project.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var project = new Project
            {
                Id = Guid.NewGuid(),
                Name = name,
                Status = ProjectStatus.Active,
                CreatedAt = DateTime.UtcNow
            };
            _dbContext.Projects.Add(project);
            projects.Add(project);
        }

        return projects;
    }

    private async Task SetProjectLinksAsync(
        Guid organizationId,
        IEnumerable<Guid> projectIds,
        IReadOnlySet<Guid> newlyCreatedProjectIds)
    {
        var requestedIds = projectIds.Distinct().ToList();
        var existingProjectIds = requestedIds.Count == 0
            ? new List<Guid>()
            : await _dbContext.Projects
                .Where(project => requestedIds.Contains(project.Id))
                .Select(project => project.Id)
                .ToListAsync();

        var missingIds = requestedIds
            .Where(id => !newlyCreatedProjectIds.Contains(id) && !existingProjectIds.Contains(id))
            .ToList();
        if (missingIds.Count > 0)
        {
            throw new BadRequestException("One or more selected projects no longer exist.");
        }

        var currentLinks = await _dbContext.OrganizationProjects
            .Where(link => link.OrganizationId == organizationId)
            .ToListAsync();
        var currentProjectIds = currentLinks.Select(link => link.ProjectId).ToHashSet();

        _dbContext.OrganizationProjects.RemoveRange(
            currentLinks.Where(link => !requestedIds.Contains(link.ProjectId)));

        var addedProjectIds = requestedIds.Where(id => !currentProjectIds.Contains(id)).ToList();
        foreach (var projectId in addedProjectIds)
        {
            _dbContext.OrganizationProjects.Add(new OrganizationProject
            {
                OrganizationId = organizationId,
                ProjectId = projectId,
                AddedAt = DateTime.UtcNow
            });
        }

        await SyncProjectContactsForOrganizationAsync(
            organizationId,
            addedProjectIds.Where(id => !newlyCreatedProjectIds.Contains(id)).ToList());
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
            .Include(o => o.Projects)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (organization == null)
        {
            throw new NotFoundException("Organization", id);
        }

        if (organization.Projects.Any())
        {
            throw new BadRequestException("Cannot delete organization because it has associated projects. Please delete or reassign all projects first.");
        }

        _dbContext.Organizations.Remove(organization);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Deleted Organization {OrgName} with ID {OrgId}", organization.Name, organization.Id);
    }
}

