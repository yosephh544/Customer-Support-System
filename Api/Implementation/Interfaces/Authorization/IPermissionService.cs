using Implementation.DTO.Authorization;

namespace Implementation.Interfaces.Authorization;

public interface IPermissionService
{
    Task<PermissionsCatalogDto> GetCatalogAsync();
    Task<IReadOnlyList<string>> GetAllPermissionIdsAsync();
    Task<IReadOnlyList<string>> GetRolePermissionsAsync(string roleName);
    Task<Dictionary<string, List<string>>> GetRolePermissionMatrixAsync();
    Task UpdateRolePermissionsAsync(string roleName, IEnumerable<string> permissions);
    Task<UserPermissionsDto> GetUserPermissionsAsync(string userId);
    Task<IReadOnlyList<string>> GetUserDirectPermissionsAsync(string userId);
    Task<IReadOnlyList<string>> GetUserEffectivePermissionsAsync(string userId);
    Task<bool> HasPermissionAsync(string userId, string permission);
    Task SetUserDirectPermissionsAsync(string userId, IEnumerable<string> permissions);

    /// <summary>Sets a user's direct permissions on behalf of <paramref name="actingUserId"/>: refuses self-changes, "*", and permissions the actor does not hold.</summary>
    Task SetUserDirectPermissionsAsync(string actingUserId, string userId, IEnumerable<string> permissions);

    /// <summary>Updates a role's permissions on behalf of <paramref name="actingUserId"/>: refuses "*" and adding permissions the actor does not hold.</summary>
    Task UpdateRolePermissionsAsync(string actingUserId, string roleName, IEnumerable<string> permissions);

    /// <summary>Throws unless the actor holds Users.ManagePermissions and every permission in the list.</summary>
    Task EnsureCanGrantPermissionsAsync(string actingUserId, IEnumerable<string> permissions);
    Task ReloadPermissionsAsync();
}

