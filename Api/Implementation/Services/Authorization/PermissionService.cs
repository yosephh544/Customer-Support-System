using System.Security.Claims;
using System.Text.Json;
using Implementation.DTO.Authorization;
using Implementation.Exceptions;
using Implementation.Helpers;
using Implementation.Interfaces.Authorization;
using Infrustructure.Enums;
using Infrustructure.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace Implementation.Services.Authorization;

public class PermissionService : IPermissionService
{
    private const string PermissionClaimType = "Permission";
    private const string WildcardPermission = "*";
    private static readonly SemaphoreSlim FileLock = new(1, 1);

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<PermissionService> _logger;

    private static PermissionsCatalogDto? _cachedCatalog;
    private static DateTime _lastLoadedTime = DateTime.MinValue;

    public PermissionService(
        UserManager<ApplicationUser> userManager,
        ILogger<PermissionService> logger)
    {
        _userManager = userManager;
        _logger = logger;
    }

    private static string GetPermissionsFilePath()
    {
        // 1. Current working directory (where the web app runs)
        var currentDirFile = Path.Combine(Directory.GetCurrentDirectory(), "permissions.json");
        if (File.Exists(currentDirFile))
        {
            return currentDirFile;
        }

        // 2. Subfolder "Api/permissions.json" if running from solution root
        var apiSubfolderFile = Path.Combine(Directory.GetCurrentDirectory(), "Api", "permissions.json");
        if (File.Exists(apiSubfolderFile))
        {
            return apiSubfolderFile;
        }

        // 3. AppContext BaseDirectory (bin output)
        var baseDirFile = Path.Combine(AppContext.BaseDirectory, "permissions.json");
        if (File.Exists(baseDirFile))
        {
            return baseDirFile;
        }

        return currentDirFile;
    }

    public async Task<PermissionsCatalogDto> GetCatalogAsync()
    {
        if (_cachedCatalog != null)
        {
            return _cachedCatalog;
        }

        await FileLock.WaitAsync();
        try
        {
            if (_cachedCatalog != null)
            {
                return _cachedCatalog;
            }

            var filePath = GetPermissionsFilePath();
            if (!File.Exists(filePath))
            {
                _logger.LogWarning("Permissions file not found at {FilePath}. Initializing empty catalog.", filePath);
                _cachedCatalog = new PermissionsCatalogDto();
                return _cachedCatalog;
            }

            var json = await File.ReadAllTextAsync(filePath);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            _cachedCatalog = JsonSerializer.Deserialize<PermissionsCatalogDto>(json, options) ?? new PermissionsCatalogDto();
            _lastLoadedTime = DateTime.UtcNow;

            return _cachedCatalog;
        }
        finally
        {
            FileLock.Release();
        }
    }

    public async Task<IReadOnlyList<string>> GetAllPermissionIdsAsync()
    {
        var catalog = await GetCatalogAsync();
        return catalog.Modules
            .SelectMany(m => m.Permissions.Select(p => p.Id))
            .Distinct()
            .OrderBy(p => p)
            .ToList();
    }

    public async Task<IReadOnlyList<string>> GetRolePermissionsAsync(string roleName)
    {
        var catalog = await GetCatalogAsync();
        if (catalog.RoleDefaultPermissions.TryGetValue(roleName, out var permissions))
        {
            if (permissions.Contains("*"))
            {
                return await GetAllPermissionIdsAsync();
            }
            return permissions.OrderBy(p => p).ToList();
        }

        return Array.Empty<string>();
    }

    public async Task<Dictionary<string, List<string>>> GetRolePermissionMatrixAsync()
    {
        var catalog = await GetCatalogAsync();
        return catalog.RoleDefaultPermissions;
    }

    public async Task UpdateRolePermissionsAsync(string roleName, IEnumerable<string> permissions)
    {
        if (!Enum.TryParse<UserRole>(roleName, true, out _))
        {
            throw new NotFoundException($"Role '{roleName}' was not found. Valid static roles are: {string.Join(", ", AppRoles.All)}.");
        }

        await FileLock.WaitAsync();
        try
        {
            var catalog = await GetCatalogAsync();
            var decryptedPermissions = SecurityHelper.DecryptList(permissions);
            var distinctPermissions = await NormalizeRequestedPermissionsAsync(decryptedPermissions);

            catalog.RoleDefaultPermissions[roleName] = distinctPermissions;

            var filePath = GetPermissionsFilePath();
            var options = new JsonSerializerOptions { WriteIndented = true };
            var json = JsonSerializer.Serialize(catalog, options);

            await File.WriteAllTextAsync(filePath, json);
            _cachedCatalog = catalog;
            _logger.LogInformation("Updated permissions for role '{RoleName}' in {FilePath}.", roleName, filePath);
        }
        finally
        {
            FileLock.Release();
        }
    }

    public async Task<UserPermissionsDto> GetUserPermissionsAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId)
            ?? throw new NotFoundException(nameof(ApplicationUser), userId);

        var userRoleName = user.Role.ToString();
        var roles = new List<string> { userRoleName };
        var catalog = await GetCatalogAsync();
        var allPermissions = await GetAllPermissionIdsAsync();

        // Calculate role permissions
        var rolePermissionsSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (catalog.RoleDefaultPermissions.TryGetValue(userRoleName, out var rolePerms))
        {
            if (rolePerms.Contains("*"))
            {
                foreach (var p in allPermissions) rolePermissionsSet.Add(p);
            }
            else
            {
                foreach (var p in rolePerms) rolePermissionsSet.Add(p);
            }
        }

        // Direct user claims
        var claims = await _userManager.GetClaimsAsync(user);
        var directPermissions = claims
            .Where(c => c.Type == PermissionClaimType)
            .Select(c => c.Value)
            .Distinct()
            .OrderBy(p => p)
            .ToList();

        // Effective permissions = Role permissions + Direct permissions
        var effectiveSet = new HashSet<string>(rolePermissionsSet, StringComparer.OrdinalIgnoreCase);
        foreach (var dp in directPermissions)
        {
            effectiveSet.Add(dp);
        }

        return new UserPermissionsDto
        {
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Role = userRoleName,
            RolePermissions = SecurityHelper.EncryptList(rolePermissionsSet.OrderBy(p => p)),
            DirectPermissions = SecurityHelper.EncryptList(directPermissions),
            EffectivePermissions = SecurityHelper.EncryptList(effectiveSet.OrderBy(p => p))
        };
    }

    public async Task<IReadOnlyList<string>> GetUserDirectPermissionsAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId)
            ?? throw new NotFoundException(nameof(ApplicationUser), userId);

        var claims = await _userManager.GetClaimsAsync(user);
        return claims
            .Where(c => c.Type == PermissionClaimType)
            .Select(c => c.Value)
            .Distinct()
            .OrderBy(p => p)
            .ToList();
    }

    public async Task<IReadOnlyList<string>> GetUserEffectivePermissionsAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId)
            ?? throw new NotFoundException(nameof(ApplicationUser), userId);

        var rawSet = await GetRawUserEffectivePermissionsAsync(user);
        return SecurityHelper.EncryptList(rawSet.OrderBy(p => p));
    }

    public async Task<bool> HasPermissionAsync(string userId, string permission)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null || !user.IsActive)
        {
            return false;
        }

        var effectivePermissions = await GetRawUserEffectivePermissionsAsync(user);
        return effectivePermissions.Contains("*") ||
               effectivePermissions.Contains(permission);
    }

    private async Task<HashSet<string>> GetRawUserEffectivePermissionsAsync(ApplicationUser user)
    {
        var userRoleName = user.Role.ToString();
        var catalog = await GetCatalogAsync();
        var allPermissions = await GetAllPermissionIdsAsync();

        var effectiveSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (catalog.RoleDefaultPermissions.TryGetValue(userRoleName, out var rolePerms))
        {
            if (rolePerms.Contains("*"))
            {
                foreach (var p in allPermissions) effectiveSet.Add(p);
            }
            else
            {
                foreach (var p in rolePerms) effectiveSet.Add(p);
            }
        }

        var claims = await _userManager.GetClaimsAsync(user);
        foreach (var claim in claims.Where(c => c.Type == PermissionClaimType))
        {
            // A direct "*" claim is never honoured: wildcard access can only come from the
            // role matrix in permissions.json, which is not editable through the API.
            if (claim.Value == WildcardPermission)
            {
                _logger.LogWarning("Ignoring wildcard direct permission claim on user {UserId}. Remove it from AspNetUserClaims.", user.Id);
                continue;
            }

            effectiveSet.Add(claim.Value);
        }

        return effectiveSet;
    }

    public async Task SetUserDirectPermissionsAsync(string userId, IEnumerable<string> permissions)
    {
        var user = await _userManager.FindByIdAsync(userId)
            ?? throw new NotFoundException(nameof(ApplicationUser), userId);

        var decryptedPermissions = SecurityHelper.DecryptList(permissions);
        var requested = await NormalizeRequestedPermissionsAsync(decryptedPermissions);

        var existingClaims = await _userManager.GetClaimsAsync(user);
        var permissionClaims = existingClaims.Where(c => c.Type == PermissionClaimType).ToList();

        if (permissionClaims.Count > 0)
        {
            await _userManager.RemoveClaimsAsync(user, permissionClaims);
        }

        var newClaims = requested
            .Select(p => new Claim(PermissionClaimType, p))
            .ToList();

        if (newClaims.Count > 0)
        {
            await _userManager.AddClaimsAsync(user, newClaims);
        }

        _logger.LogInformation("Updated direct permissions for user {UserId} ({Count} assigned).", userId, newClaims.Count);
    }

    public async Task SetUserDirectPermissionsAsync(string actingUserId, string userId, IEnumerable<string> permissions)
    {
        if (string.Equals(actingUserId, userId, StringComparison.Ordinal))
        {
            throw new ForbiddenException("You cannot change your own permissions.");
        }

        if (!await HasPermissionAsync(actingUserId, "Users.ManagePermissions"))
        {
            throw new ForbiddenException("You do not have permission to manage user permissions.");
        }

        var requested = await NormalizeRequestedPermissionsAsync(SecurityHelper.DecryptList(permissions));
        var current = await GetUserDirectPermissionsAsync(userId);
        var currentSet = current.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = requested.Where(p => !currentSet.Contains(p)).ToList();
        var removed = current.Where(p => !requested.Contains(p, StringComparer.OrdinalIgnoreCase)).ToList();

        await EnsureActorHoldsAsync(actingUserId, added);
        await SetUserDirectPermissionsAsync(userId, requested);

        _logger.LogWarning(
            "AUDIT: user {ActingUserId} changed direct permissions of user {UserId}. Added: [{Added}]. Removed: [{Removed}].",
            actingUserId, userId, string.Join(", ", added), string.Join(", ", removed));
    }

    public async Task UpdateRolePermissionsAsync(string actingUserId, string roleName, IEnumerable<string> permissions)
    {
        if (!Enum.TryParse<UserRole>(roleName, true, out var role))
        {
            throw new NotFoundException($"Role '{roleName}' was not found. Valid static roles are: {string.Join(", ", AppRoles.All)}.");
        }

        var requested = await NormalizeRequestedPermissionsAsync(SecurityHelper.DecryptList(permissions));
        var current = await GetRolePermissionsAsync(role.ToString());
        var currentSet = current.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = requested.Where(p => !currentSet.Contains(p)).ToList();
        var removed = current.Where(p => !requested.Contains(p, StringComparer.OrdinalIgnoreCase)).ToList();

        await EnsureActorHoldsAsync(actingUserId, added);
        await UpdateRolePermissionsAsync(role.ToString(), requested);

        _logger.LogWarning(
            "AUDIT: user {ActingUserId} changed permissions of role {RoleName}. Added: [{Added}]. Removed: [{Removed}].",
            actingUserId, role, string.Join(", ", added), string.Join(", ", removed));
    }

    public async Task EnsureCanGrantPermissionsAsync(string actingUserId, IEnumerable<string> permissions)
    {
        if (!await HasPermissionAsync(actingUserId, "Users.ManagePermissions"))
        {
            throw new ForbiddenException("You do not have permission to assign direct permissions.");
        }

        var requested = await NormalizeRequestedPermissionsAsync(SecurityHelper.DecryptList(permissions));
        await EnsureActorHoldsAsync(actingUserId, requested);
    }

    /// <summary>
    /// Rejects the wildcard and any id that is not in the catalog, and returns the distinct list.
    /// </summary>
    private async Task<List<string>> NormalizeRequestedPermissionsAsync(IEnumerable<string> permissions)
    {
        var list = permissions
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim())
            .ToList();

        if (list.Any(p => p == WildcardPermission))
        {
            throw new BadRequestException("The wildcard permission \"*\" cannot be assigned. Grant specific permissions instead.");
        }

        var catalogIds = await GetAllPermissionIdsAsync();
        var byId = catalogIds.ToDictionary(p => p, p => p, StringComparer.OrdinalIgnoreCase);
        var unknown = list.Where(p => !byId.ContainsKey(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (unknown.Count > 0)
        {
            throw new BadRequestException("Unknown permission ids.", unknown);
        }

        // Use the catalog's spelling so comparisons stay consistent.
        return list.Select(p => byId[p]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private async Task EnsureActorHoldsAsync(string actingUserId, IReadOnlyCollection<string> permissions)
    {
        if (permissions.Count == 0)
        {
            return;
        }

        var actor = await _userManager.FindByIdAsync(actingUserId);
        if (actor == null || !actor.IsActive)
        {
            throw new ForbiddenException();
        }

        var held = await GetRawUserEffectivePermissionsAsync(actor);
        var missing = permissions.Where(p => !held.Contains(p)).ToList();
        if (missing.Count > 0)
        {
            throw new ForbiddenException($"You can only grant permissions you hold yourself. Missing: {string.Join(", ", missing)}.");
        }
    }

    public Task ReloadPermissionsAsync()
    {
        _cachedCatalog = null;
        return Task.CompletedTask;
    }
}
