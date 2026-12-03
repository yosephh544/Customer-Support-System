using Implementation.Datas;
using Implementation.DTO.Common;
using Implementation.DTO.Modules;
using Implementation.DTO.Projects;
using Implementation.Exceptions;
using Implementation.Interfaces.Projects;
using Infrustructure.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Implementation.Services.Projects;

public class ProjectService : IProjectService
{
    private readonly ApplicationDbContext _dbContext;
    private readonly ILogger<ProjectService> _logger;

    public ProjectService(ApplicationDbContext dbContext, ILogger<ProjectService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<PagedResult<ProjectSummaryDto>> GetProjectsAsync(ProjectFilterRequest filter)
    {
        var query = _dbContext.Projects
            .AsNoTracking()
            .AsQueryable();

        // Search Term Filter
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var search = filter.SearchTerm.Trim().ToLower();
            query = query.Where(p => p.Name.ToLower().Contains(search) ||
                                     p.Organizations.Any(o => o.Name.ToLower().Contains(search)));
        }

        // Organization Filter (projects can be shared by several organizations)
        if (filter.OrganizationId.HasValue)
        {
            var organizationId = filter.OrganizationId.Value;
            query = query.Where(p => p.Organizations.Any(o => o.Id == organizationId));
        }

        // Status Filter
        if (filter.Status.HasValue)
        {
            query = query.Where(p => p.Status == filter.Status.Value);
        }

        // Sorting
        query = filter.SortBy?.ToLower() switch
        {
            "name" => filter.IsDescending ? query.OrderByDescending(p => p.Name) : query.OrderBy(p => p.Name),
            "status" => filter.IsDescending ? query.OrderByDescending(p => p.Status) : query.OrderBy(p => p.Status),
            "createdat" => filter.IsDescending ? query.OrderByDescending(p => p.CreatedAt) : query.OrderBy(p => p.CreatedAt),
            _ => query.OrderByDescending(p => p.CreatedAt)
        };

        var safePageNumber = filter.PageNumber < 1 ? 1 : filter.PageNumber;
        var safePageSize = filter.PageSize < 1 ? 10 : (filter.PageSize > 100 ? 100 : filter.PageSize);

        var totalCount = await query.CountAsync();
        var pagedProjects = await query
            .Skip((safePageNumber - 1) * safePageSize)
            .Take(safePageSize)
            .Include(p => p.Organizations)
            .Include(p => p.ProjectModules)
            .ToListAsync();

        return new PagedResult<ProjectSummaryDto>
        {
            Items = pagedProjects.Select(MapProjectSummary).ToList(),
            TotalCount = totalCount,
            PageNumber = safePageNumber,
            PageSize = safePageSize
        };
    }

    public async Task<ProjectDetailsDto> GetProjectByIdAsync(Guid id)
    {
        var project = await _dbContext.Projects
            .AsNoTracking()
            .Include(p => p.Organizations)
            .Include(p => p.ProjectModules)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project == null)
        {
            throw new NotFoundException("Project", id);
        }

        var details = new ProjectDetailsDto
        {
            Id = project.Id,
            OrganizationId = project.Organizations.OrderBy(o => o.Name).Select(o => (Guid?)o.Id).FirstOrDefault(),
            OrganizationName = JoinOrganizations(project),
            OrganizationIds = project.Organizations.OrderBy(o => o.Name).Select(o => o.Id).ToList(),
            OrganizationNames = project.Organizations.OrderBy(o => o.Name).Select(o => o.Name).ToList(),
            Name = project.Name,
            Description = project.Description,
            Status = project.Status,
            StartDate = project.StartDate,
            EndDate = project.EndDate,
            ModuleCount = project.ProjectModules.Count,
            ContactPersonName = project.ContactPersonName,
            ContactPersonPhone = project.ContactPersonPhone,
            SecondaryContactPersonName = project.SecondaryContactPersonName,
            SecondaryContactPersonPhone = project.SecondaryContactPersonPhone,
            CreatedAt = project.CreatedAt,
            UpdatedAt = project.UpdatedAt,
            Modules = project.ProjectModules.OrderBy(pm => pm.Name).Select(pm => new ProjectModuleDto
            {
                Id = pm.Id,
                ProjectId = pm.ProjectId,
                ProjectName = project.Name,
                Name = pm.Name,
                IsEnabled = pm.IsEnabled,
                Version = pm.Version,
                Description = pm.Description,
                ContactPersonName = pm.ContactPersonName,
                ContactPersonPhone = pm.ContactPersonPhone,
                SecondaryContactPersonName = pm.SecondaryContactPersonName,
                SecondaryContactPersonPhone = pm.SecondaryContactPersonPhone,
                CreatedAt = pm.CreatedAt,
                UpdatedAt = pm.UpdatedAt
            }).ToList()
        };

        return details;
    }

    public async Task<List<ProjectSummaryDto>> GetProjectsByOrganizationIdAsync(Guid organizationId)
    {
        var orgExists = await _dbContext.Organizations.AnyAsync(o => o.Id == organizationId);
        if (!orgExists)
        {
            throw new NotFoundException("Organization", organizationId);
        }

        var projects = await _dbContext.Projects
            .AsNoTracking()
            .Where(p => p.Organizations.Any(o => o.Id == organizationId))
            .Include(p => p.Organizations)
            .Include(p => p.ProjectModules)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        return projects.Select(MapProjectSummary).ToList();
    }

    public async Task<ProjectDetailsDto> CreateProjectAsync(CreateProjectDto dto)
    {
        var project = new Project
        {
            Id = Guid.NewGuid(),
            Name = dto.Name.Trim(),
            Description = dto.Description?.Trim(),
            Status = dto.Status,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            ContactPersonName = dto.ContactPersonName?.Trim(),
            ContactPersonPhone = dto.ContactPersonPhone?.Trim(),
            SecondaryContactPersonName = dto.SecondaryContactPersonName?.Trim(),
            SecondaryContactPersonPhone = dto.SecondaryContactPersonPhone?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Projects.Add(project);

        if (dto.Modules != null && dto.Modules.Count > 0)
        {
            foreach (var modDto in dto.Modules)
            {
                if (!string.IsNullOrWhiteSpace(modDto.Name))
                {
                    _dbContext.ProjectModules.Add(new ProjectModule
                    {
                        Id = Guid.NewGuid(),
                        ProjectId = project.Id,
                        Name = modDto.Name.Trim(),
                        Version = string.IsNullOrWhiteSpace(modDto.Version) ? "v1.0" : modDto.Version.Trim(),
                        Description = modDto.Description?.Trim(),
                        IsEnabled = true,
                        ContactPersonName = modDto.ContactPersonName?.Trim(),
                        ContactPersonPhone = modDto.ContactPersonPhone?.Trim(),
                        SecondaryContactPersonName = modDto.SecondaryContactPersonName?.Trim(),
                        SecondaryContactPersonPhone = modDto.SecondaryContactPersonPhone?.Trim(),
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }
        }

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Created Project {Name} with ID {Id}", project.Name, project.Id);

        return await GetProjectByIdAsync(project.Id);
    }

    public async Task<ProjectDetailsDto> UpdateProjectAsync(Guid id, UpdateProjectDto dto)
    {
        var project = await _dbContext.Projects.FirstOrDefaultAsync(p => p.Id == id);

        if (project == null)
        {
            throw new NotFoundException("Project", id);
        }

        project.Name = dto.Name.Trim();
        project.Description = dto.Description?.Trim();
        project.Status = dto.Status;
        project.StartDate = dto.StartDate;
        project.EndDate = dto.EndDate;
        project.ContactPersonName = dto.ContactPersonName?.Trim();
        project.ContactPersonPhone = dto.ContactPersonPhone?.Trim();
        project.SecondaryContactPersonName = dto.SecondaryContactPersonName?.Trim();
        project.SecondaryContactPersonPhone = dto.SecondaryContactPersonPhone?.Trim();
        project.UpdatedAt = DateTime.UtcNow;

        await SyncProjectContactPersonAsync(
            project.Id,
            dto.ContactPersonName,
            dto.ContactPersonPhone,
            isPrimary: true);
        await SyncProjectContactPersonAsync(
            project.Id,
            dto.SecondaryContactPersonName,
            dto.SecondaryContactPersonPhone,
            isPrimary: false);

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Updated Project {Name} with ID {Id}", project.Name, project.Id);

        return await GetProjectByIdAsync(project.Id);
    }

    public async Task DeleteProjectAsync(Guid id)
    {
        var project = await _dbContext.Projects
            .Include(p => p.ProjectModules)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (project == null)
        {
            throw new NotFoundException("Project", id);
        }

        // Soft delete: keep the project and its modules for audit.
        project.IsActive = false;
        project.UpdatedAt = DateTime.UtcNow;
        foreach (var module in project.ProjectModules)
        {
            module.IsActive = false;
            module.UpdatedAt = DateTime.UtcNow;
        }

        var contracts = await _dbContext.OrganizationContracts
            .Where(contract => contract.ProjectId == id && contract.IsActive)
            .ToListAsync();
        foreach (var contract in contracts)
        {
            contract.IsActive = false;
            contract.UpdatedAt = DateTime.UtcNow;
        }

        var contacts = await _dbContext.ContactPersons
            .Where(contact => contact.ProjectId == id && contact.IsActive)
            .ToListAsync();
        foreach (var contact in contacts)
        {
            contact.IsActive = false;
            contact.UpdatedAt = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Deactivated Project {Name} with ID {Id}", project.Name, project.Id);
    }

    private async Task SyncProjectContactPersonAsync(Guid projectId, string? name, string? phone, bool isPrimary)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone))
        {
            return;
        }

        var existingContacts = await _dbContext.ContactPersons
            .Where(cp => cp.ProjectId == projectId && cp.ProjectModuleId == null && cp.IsPrimary == isPrimary)
            .ToListAsync();

        if (existingContacts.Count > 0)
        {
            foreach (var contact in existingContacts)
            {
                contact.FullName = name.Trim();
                contact.Phone = phone.Trim();
                contact.UpdatedAt = DateTime.UtcNow;
            }
            return;
        }

        var linkedOrganizationIds = await _dbContext.OrganizationProjects
            .Where(link => link.ProjectId == projectId)
            .Select(link => link.OrganizationId)
            .ToListAsync();

        foreach (var organizationId in linkedOrganizationIds)
        {
            _dbContext.ContactPersons.Add(new ContactPerson
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                ProjectId = projectId,
                FullName = name.Trim(),
                Phone = phone.Trim(),
                IsPrimary = isPrimary,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });
        }
    }

    private static ProjectSummaryDto MapProjectSummary(Project project)
    {
        var organizations = project.Organizations.OrderBy(o => o.Name).ToList();
        return new ProjectSummaryDto
        {
            Id = project.Id,
            OrganizationId = organizations.Select(o => (Guid?)o.Id).FirstOrDefault(),
            OrganizationName = JoinOrganizations(organizations),
            OrganizationIds = organizations.Select(o => o.Id).ToList(),
            OrganizationNames = organizations.Select(o => o.Name).ToList(),
            Name = project.Name,
            Description = project.Description,
            Status = project.Status,
            StartDate = project.StartDate,
            EndDate = project.EndDate,
            ModuleCount = project.ProjectModules.Count,
            ContactPersonName = project.ContactPersonName,
            ContactPersonPhone = project.ContactPersonPhone,
            SecondaryContactPersonName = project.SecondaryContactPersonName,
            SecondaryContactPersonPhone = project.SecondaryContactPersonPhone,
            CreatedAt = project.CreatedAt,
            UpdatedAt = project.UpdatedAt
        };
    }

    private static string JoinOrganizations(Project project) => JoinOrganizations(project.Organizations);

    private static string JoinOrganizations(IEnumerable<Organization> organizations) =>
        string.Join(", ", organizations.OrderBy(o => o.Name).Select(o => o.Name));
}
