using Implementation.Datas;
using Implementation.DTO.Commercial;
using Implementation.DTO.Common;
using Implementation.Exceptions;
using Implementation.Interfaces.Commercial;
using Implementation.Interfaces.Notifications;
using Infrustructure.Enums;
using Infrustructure.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Implementation.Services.Commercial;

/// <summary>
/// After Sales closes a deal, Customer Relations owns the customer's use of each project:
/// regular follow-ups, health, and spotting new projects to refer back to Sales.
/// Social Media sees only customers that agreed to be featured.
/// </summary>
public class ClientAccountService : IClientAccountService
{
    private readonly ApplicationDbContext _context;
    private readonly ILeadService _leadService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<ClientAccountService> _logger;

    public ClientAccountService(
        ApplicationDbContext context,
        ILeadService leadService,
        INotificationService notificationService,
        ILogger<ClientAccountService> logger)
    {
        _context = context;
        _leadService = leadService;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<PagedResult<ClientAccountDto>> GetAccountsAsync(ClientAccountFilterRequest filter, string? restrictToManagerId)
    {
        await EnsureAccountsForAllCustomersAsync();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = AccountsQuery();

        if (restrictToManagerId != null)
            query = query.Where(a => a.RelationshipManagerUserId == restrictToManagerId);
        else if (!string.IsNullOrWhiteSpace(filter.RelationshipManagerUserId))
            query = query.Where(a => a.RelationshipManagerUserId == filter.RelationshipManagerUserId);

        if (filter.UnassignedOnly && restrictToManagerId == null)
            query = query.Where(a => a.RelationshipManagerUserId == null);
        if (filter.Health.HasValue)
            query = query.Where(a => a.Health == filter.Health.Value);
        if (filter.DueOnly)
            query = query.Where(a => a.NextFollowUpDate != null && a.NextFollowUpDate <= today);
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var search = filter.SearchTerm.Trim().ToLower();
            query = query.Where(a => a.Organization.Name.ToLower().Contains(search) || a.Project.Name.ToLower().Contains(search));
        }

        var total = await query.CountAsync();
        var accounts = await query
            .OrderBy(a => a.NextFollowUpDate == null)
            .ThenBy(a => a.NextFollowUpDate)
            .ThenBy(a => a.Organization.Name)
            .Skip((filter.PageNumber - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync();

        var contractEnds = await CurrentContractEndsAsync(accounts);
        var items = accounts.Select(a => MapToDto(a, today, contractEnds, includeFollowUps: false)).ToList();
        return new PagedResult<ClientAccountDto>(items, total, filter.PageNumber, filter.PageSize);
    }

    public async Task<ClientAccountDto> GetAccountAsync(Guid id, string? restrictToManagerId)
    {
        var account = await LoadAccountAsync(id, restrictToManagerId, includeFollowUps: true);
        var contractEnds = await CurrentContractEndsAsync(new[] { account });
        return MapToDto(account, DateOnly.FromDateTime(DateTime.UtcNow), contractEnds, includeFollowUps: true);
    }

    public async Task<ClientAccountDto> AssignRelationshipManagerAsync(Guid id, AssignRelationshipManagerDto request)
    {
        var account = await _context.ClientAccounts
            .Include(a => a.Organization)
            .Include(a => a.Project)
            .FirstOrDefaultAsync(a => a.Id == id && a.IsActive)
            ?? throw new NotFoundException("Client account not found.");

        var managerId = string.IsNullOrWhiteSpace(request.RelationshipManagerUserId) ? null : request.RelationshipManagerUserId;
        if (managerId != null)
        {
            var isCustomerRelations = await _context.Users.AnyAsync(u =>
                u.Id == managerId && u.IsActive && u.Role == UserRole.CustomerRelations);
            if (!isCustomerRelations)
                throw new BadRequestException("The relationship manager must be an active Customer Relations user.");
        }

        var changed = account.RelationshipManagerUserId != managerId;
        account.RelationshipManagerUserId = managerId;
        account.NextFollowUpDate ??= DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);
        account.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        if (changed && managerId != null)
        {
            await TryNotifyAsync(() => _notificationService.CreateNotificationAsync(
                managerId,
                "Customer Assigned to You",
                $"You now look after '{account.Organization.Name}' on '{account.Project.Name}'.",
                "ClientAccountHandover",
                account.Id.ToString()));
        }

        return await GetAccountAsync(id, null);
    }

    public async Task<ClientAccountDto> AddFollowUpAsync(Guid id, CreateClientFollowUpDto request, string currentUserId, string? restrictToManagerId)
    {
        var account = await LoadAccountAsync(id, restrictToManagerId, includeFollowUps: false);

        if (string.IsNullOrWhiteSpace(request.Notes))
            throw new BadRequestException("Write down what was discussed.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (request.NextFollowUpDate.HasValue && request.NextFollowUpDate.Value <= today)
            throw new BadRequestException("The next follow-up must be a future date.");

        var now = DateTime.UtcNow;
        _context.ClientFollowUps.Add(new ClientFollowUp
        {
            ClientAccountId = account.Id,
            RecordedByUserId = currentUserId,
            Channel = request.Channel.Trim(),
            Health = request.Health,
            Notes = request.Notes.Trim(),
            NextFollowUpDate = request.NextFollowUpDate,
            CreatedAt = now
        });

        account.Health = request.Health;
        account.LastFollowUpAt = now;
        // Without a date, check in again in 30 days (sooner when the customer is unhappy).
        account.NextFollowUpDate = request.NextFollowUpDate
            ?? today.AddDays(request.Health is AccountHealth.AtRisk or AccountHealth.NeedsAttention ? 7 : 30);
        account.UpdatedAt = now;
        await _context.SaveChangesAsync();

        if (request.Health == AccountHealth.AtRisk)
        {
            await TryNotifyAsync(() => _notificationService.CreateNotificationForRoleAsync(
                UserRole.MarketingHead,
                "Customer At Risk",
                $"'{account.Organization.Name}' was marked at risk on '{account.Project.Name}': {Shorten(request.Notes, 160)}",
                "ClientAccountAtRisk",
                account.Id.ToString()));
        }

        return await GetAccountAsync(id, null);
    }

    public async Task<ClientAccountDto> RequestShowcaseAsync(Guid id, string? restrictToManagerId)
    {
        var account = await LoadAccountAsync(id, restrictToManagerId, includeFollowUps: false);
        if (account.PromotionStatus is PromotionStatus.Requested or PromotionStatus.InProgress or PromotionStatus.Published)
            throw new BadRequestException($"A showcase for this customer is already {account.PromotionStatus}.");

        account.PromotionStatus = PromotionStatus.Requested;
        account.PromotionNotes = null;
        account.PromotionUrl = null;
        account.PromotionUpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        await TryNotifyAsync(() => _notificationService.CreateNotificationForRoleAsync(
            UserRole.SocialMedia,
            "New Customer Showcase",
            $"'{account.Organization.Name}' agreed to be featured with '{account.Project.Name}'.",
            "ClientShowcase",
            account.Id.ToString()));

        return await GetAccountAsync(id, null);
    }

    public async Task<LeadDto> ReferNewProjectAsync(Guid id, ReferNewProjectDto request, string currentUserId, string? restrictToManagerId)
    {
        var account = await LoadAccountAsync(id, restrictToManagerId, includeFollowUps: false);

        var contact = await _context.ContactPersons
            .AsNoTracking()
            .Where(c => c.OrganizationId == account.OrganizationId && (c.Email != null || c.Phone != ""))
            .OrderByDescending(c => c.ProjectId == account.ProjectId)
            .ThenByDescending(c => c.IsPrimary)
            .FirstOrDefaultAsync();

        var email = contact?.Email ?? account.Organization.Email;
        var phone = string.IsNullOrWhiteSpace(contact?.Phone) ? account.Organization.Phone : contact!.Phone;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(phone))
            throw new BadRequestException("Add an email and phone number for this customer's contact before referring a new project.");

        var referrer = await _context.Users.AsNoTracking()
            .Where(u => u.Id == currentUserId).Select(u => u.FullName).FirstOrDefaultAsync();

        // LeadService rejects a project the customer already uses, so Sales never gets an existing project.
        var lead = await _leadService.CreateLeadAsync(new CreateLeadDto
        {
            FullName = contact?.FullName ?? account.Organization.Name,
            OrganizationName = account.Organization.Name,
            Email = email!,
            PhoneNumber = phone!,
            Region = account.Organization.Address ?? "Addis Ababa",
            Source = LeadSource.DirectReferral,
            EstimatedValueETB = request.EstimatedValueETB,
            Notes = $"Referred by Customer Relations ({referrer ?? "officer"}) from the '{account.Project.Name}' account: {request.Notes.Trim()}",
            ExistingOrganizationId = account.OrganizationId,
            ProjectId = request.ProjectId
        }, currentUserId);

        await TryNotifyAsync(() => _notificationService.CreateNotificationForRoleAsync(
            UserRole.MarketingHead,
            "New Project Referral",
            $"Customer Relations referred a new project for existing customer '{account.Organization.Name}'. Assign it to a Sales rep.",
            "LeadReferral",
            lead.Id.ToString()));

        return lead;
    }

    public async Task<List<ClientShowcaseDto>> GetShowcasesAsync()
    {
        return await _context.ClientAccounts
            .AsNoTracking()
            .Where(a => a.IsActive && a.PromotionStatus != PromotionStatus.NotRequested)
            .OrderBy(a => a.PromotionStatus == PromotionStatus.Requested ? 0 : a.PromotionStatus == PromotionStatus.InProgress ? 1 : 2)
            .ThenByDescending(a => a.PromotionUpdatedAt)
            .Select(a => new ClientShowcaseDto
            {
                AccountId = a.Id,
                OrganizationName = a.Organization.Name,
                ProjectName = a.Project.Name,
                ProjectDescription = a.Project.Description,
                PromotionStatus = a.PromotionStatus,
                PromotionNotes = a.PromotionNotes,
                PromotionUrl = a.PromotionUrl,
                PromotionUpdatedAt = a.PromotionUpdatedAt
            })
            .ToListAsync();
    }

    public async Task<ClientShowcaseDto> UpdateShowcaseAsync(Guid id, UpdateShowcaseDto request)
    {
        var account = await _context.ClientAccounts
            .FirstOrDefaultAsync(a => a.Id == id && a.IsActive && a.PromotionStatus != PromotionStatus.NotRequested)
            ?? throw new NotFoundException("Showcase not found. Customer Relations must record the customer's consent first.");

        if (request.Status is not (PromotionStatus.InProgress or PromotionStatus.Published or PromotionStatus.Declined))
            throw new BadRequestException("A showcase can be moved to InProgress, Published or Declined.");

        string? url = null;
        if (!string.IsNullOrWhiteSpace(request.Url))
        {
            if (!Uri.TryCreate(request.Url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new BadRequestException("The post link must be an https URL.");
            url = uri.ToString();
        }

        if (request.Status == PromotionStatus.Published && url == null)
            throw new BadRequestException("Add the link to the published post.");

        account.PromotionStatus = request.Status;
        account.PromotionNotes = string.IsNullOrWhiteSpace(request.Notes) ? account.PromotionNotes : request.Notes.Trim();
        account.PromotionUrl = url ?? account.PromotionUrl;
        account.PromotionUpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return (await GetShowcasesAsync()).First(s => s.AccountId == id);
    }

    /// <summary>
    /// Every organization-project pair is a client account. Pairs created before this feature, or through
    /// the organizations screen, get their account here the first time accounts are listed.
    /// </summary>
    private async Task EnsureAccountsForAllCustomersAsync()
    {
        var missing = await _context.OrganizationProjects
            .Where(link => !_context.ClientAccounts.Any(a => a.OrganizationId == link.OrganizationId && a.ProjectId == link.ProjectId))
            .Select(link => new { link.OrganizationId, link.ProjectId })
            .ToListAsync();
        if (missing.Count == 0)
            return;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        _context.ClientAccounts.AddRange(missing.Select(link => new ClientAccount
        {
            OrganizationId = link.OrganizationId,
            ProjectId = link.ProjectId,
            NextFollowUpDate = today,
            CreatedAt = DateTime.UtcNow
        }));

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Another request created the same accounts at the same moment; the unique index kept one each.
            _logger.LogInformation(ex, "Client accounts were created concurrently; continuing.");
            foreach (var entry in _context.ChangeTracker.Entries<ClientAccount>().Where(e => e.State == EntityState.Added).ToList())
                entry.State = EntityState.Detached;
        }
    }

    private IQueryable<ClientAccount> AccountsQuery() =>
        _context.ClientAccounts
            .AsNoTracking()
            .Include(a => a.Organization)
            .Include(a => a.Project)
            .Include(a => a.RelationshipManager)
            .Where(a => a.IsActive);

    private async Task<ClientAccount> LoadAccountAsync(Guid id, string? restrictToManagerId, bool includeFollowUps)
    {
        IQueryable<ClientAccount> query = _context.ClientAccounts
            .Include(a => a.Organization)
            .Include(a => a.Project)
            .Include(a => a.RelationshipManager);
        if (includeFollowUps)
            query = query.Include(a => a.FollowUps).ThenInclude(f => f.RecordedByUser);

        var account = await query.FirstOrDefaultAsync(a => a.Id == id && a.IsActive)
            ?? throw new NotFoundException("Client account not found.");

        if (restrictToManagerId != null && account.RelationshipManagerUserId != restrictToManagerId)
            throw new ForbiddenException("You can only work on customers assigned to you.");

        return account;
    }

    private async Task<Dictionary<(Guid, Guid), DateOnly>> CurrentContractEndsAsync(IEnumerable<ClientAccount> accounts)
    {
        var organizationIds = accounts.Select(a => a.OrganizationId).Distinct().ToList();
        if (organizationIds.Count == 0)
            return new();

        var contracts = await _context.OrganizationContracts
            .AsNoTracking()
            .Where(c => organizationIds.Contains(c.OrganizationId) && c.Status == OrganizationContractStatus.Current)
            .Select(c => new { c.OrganizationId, c.ProjectId, c.EndDate })
            .ToListAsync();

        return contracts
            .GroupBy(c => (c.OrganizationId, c.ProjectId))
            .ToDictionary(g => g.Key, g => g.Max(c => c.EndDate));
    }

    private static ClientAccountDto MapToDto(ClientAccount a, DateOnly today, Dictionary<(Guid, Guid), DateOnly> contractEnds, bool includeFollowUps)
    {
        return new ClientAccountDto
        {
            Id = a.Id,
            OrganizationId = a.OrganizationId,
            OrganizationName = a.Organization?.Name ?? string.Empty,
            ProjectId = a.ProjectId,
            ProjectName = a.Project?.Name ?? string.Empty,
            RelationshipManagerUserId = a.RelationshipManagerUserId,
            RelationshipManagerName = a.RelationshipManager?.FullName,
            Health = a.Health,
            LastFollowUpAt = a.LastFollowUpAt,
            NextFollowUpDate = a.NextFollowUpDate,
            IsFollowUpDue = a.NextFollowUpDate.HasValue && a.NextFollowUpDate.Value <= today,
            ContractEndDate = contractEnds.TryGetValue((a.OrganizationId, a.ProjectId), out var end) ? end : null,
            PromotionStatus = a.PromotionStatus,
            CreatedAt = a.CreatedAt,
            FollowUps = includeFollowUps
                ? a.FollowUps
                    .OrderByDescending(f => f.CreatedAt)
                    .Select(f => new ClientFollowUpDto
                    {
                        Id = f.Id,
                        RecordedByUserId = f.RecordedByUserId,
                        RecordedByName = f.RecordedByUser?.FullName,
                        Channel = f.Channel,
                        Health = f.Health,
                        Notes = f.Notes,
                        NextFollowUpDate = f.NextFollowUpDate,
                        CreatedAt = f.CreatedAt
                    })
                    .ToList()
                : new()
        };
    }

    private static string Shorten(string text, int max) =>
        text.Length <= max ? text : text[..max] + "...";

    private async Task TryNotifyAsync(Func<Task> send)
    {
        try
        {
            await send();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send a client account notification.");
        }
    }
}
