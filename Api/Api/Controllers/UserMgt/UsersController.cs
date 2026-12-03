using System.Security.Claims;
using Api.Authorization;
using Implementation.DTO.Authorization;
using Implementation.DTO.Common;
using Implementation.DTO.UserMgt;
using Implementation.Interfaces.Authorization;
using Implementation.Interfaces.UserMgt;
using Infrustructure.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.UserMgt;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController : ControllerBase
{
    private static readonly HashSet<UserRole> SupportModuleRoles = new()
    {
        UserRole.SupportHead,
        UserRole.SupportAgent
    };

    private static readonly HashSet<UserRole> MarketingModuleRoles = new()
    {
        UserRole.MarketingHead,
        UserRole.Sales,
        UserRole.SocialMedia,
        UserRole.CustomerRelations
    };

    private readonly IUserService _userService;
    private readonly IPermissionService _permissionService;

    public UsersController(IUserService userService, IPermissionService permissionService)
    {
        _userService = userService;
        _permissionService = permissionService;
    }

    // Module heads may only manage users whose role belongs to their own module; admins are unrestricted.
    private (string Label, HashSet<UserRole> Roles)? GetManagedModule()
    {
        if (User.IsInRole(nameof(UserRole.SupportHead)))
        {
            return ("support team", SupportModuleRoles);
        }
        if (User.IsInRole(nameof(UserRole.MarketingHead)))
        {
            return ("marketing team", MarketingModuleRoles);
        }
        return null;
    }

    private ObjectResult ModuleScopeViolation(string moduleLabel)
    {
        return StatusCode(
            StatusCodes.Status403Forbidden,
            ApiResponse.Fail(
                $"You can only manage users in the {moduleLabel}.",
                statusCode: StatusCodes.Status403Forbidden));
    }

    private ObjectResult Forbidden(string message)
    {
        return StatusCode(
            StatusCodes.Status403Forbidden,
            ApiResponse.Fail(message, statusCode: StatusCodes.Status403Forbidden));
    }

    private static bool ChangesSignInDetails(UserDetailsDto current, string? newPassword, string? newEmail, string? newUserName)
    {
        return !string.IsNullOrWhiteSpace(newPassword) ||
               (!string.IsNullOrWhiteSpace(newEmail) &&
                !string.Equals(newEmail.Trim(), current.Email, StringComparison.OrdinalIgnoreCase)) ||
               (!string.IsNullOrWhiteSpace(newUserName) &&
                !string.Equals(newUserName.Trim(), current.UserName, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsModuleHead(UserRole role) => role is UserRole.MarketingHead or UserRole.SupportHead;

    private static bool IsModuleHead(string roleName) =>
        Enum.TryParse<UserRole>(roleName, true, out var parsedRole) && IsModuleHead(parsedRole);

    // A module head manages the non-head roles of their own module. Heads themselves are
    // registered and managed only by an administrator.
    private static bool IsRoleManageable(string roleName, HashSet<UserRole> allowedRoles) =>
        IsRoleInScope(roleName, allowedRoles) && !IsModuleHead(roleName);

    private ObjectResult? RequireAdminForHeadRole(UserRole? requestedRole)
    {
        if (requestedRole.HasValue && IsModuleHead(requestedRole.Value) && !User.IsInRole(AppRoles.Admin))
        {
            return Forbidden("Only an administrator can register or assign a module head.");
        }
        return null;
    }

    private static bool IsRoleInScope(string roleName, HashSet<UserRole> allowedRoles)
    {
        return Enum.TryParse<UserRole>(roleName, true, out var parsedRole) && allowedRoles.Contains(parsedRole);
    }

    [HttpGet]
    [HasPermission("Users.View")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<UserSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers([FromQuery] UserFilterRequest filter)
    {
        var module = GetManagedModule();
        if (module.HasValue)
        {
            filter.Roles = module.Value.Roles.Select(role => role.ToString()).ToList();
        }

        var result = await _userService.GetUsersAsync(filter);
        return Ok(ApiResponse<PagedResult<UserSummaryDto>>.SuccessResult(result));
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ApiResponse<UserDetailsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserById(string id)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var targetId = id;
        if (id.Equals("me", StringComparison.OrdinalIgnoreCase))
        {
            targetId = currentUserId;
            if (string.IsNullOrEmpty(targetId))
            {
                return Unauthorized(ApiResponse.Fail("User is not authenticated.", statusCode: StatusCodes.Status401Unauthorized));
            }
        }

        // Anyone may read their own record; reading someone else's needs Users.View.
        if (targetId != currentUserId &&
            (string.IsNullOrEmpty(currentUserId) || !await _permissionService.HasPermissionAsync(currentUserId, "Users.View")))
        {
            return Forbidden("You do not have permission to view other users.");
        }

        var result = await _userService.GetUserByIdAsync(targetId);

        var module = GetManagedModule();
        if (module.HasValue &&
            targetId != currentUserId &&
            !IsRoleInScope(result.Role, module.Value.Roles))
        {
            return ModuleScopeViolation(module.Value.Label);
        }

        return Ok(ApiResponse<UserDetailsDto>.SuccessResult(result));
    }

    [HttpPost]
    [HasPermission("Users.Create")]
    [ProducesResponseType(typeof(ApiResponse<UserDetailsDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserDto request)
    {
        var requestedRole = request.Role;
        if (request.Roles is { Count: > 0 } &&
            Enum.TryParse<UserRole>(request.Roles[0], true, out var parsedRole))
        {
            requestedRole = parsedRole;
        }

        if (RequireAdminForHeadRole(requestedRole) is { } headDenied)
        {
            return headDenied;
        }

        var module = GetManagedModule();
        if (module.HasValue && !module.Value.Roles.Contains(requestedRole))
        {
            return ModuleScopeViolation(module.Value.Label);
        }

        // Direct permissions on a new account are a permission grant: the caller needs
        // Users.ManagePermissions and must already hold every permission being granted.
        if (request.DirectPermissions is { Count: > 0 })
        {
            var actingUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(actingUserId))
            {
                return Unauthorized(ApiResponse.Fail("User is not authenticated.", statusCode: StatusCodes.Status401Unauthorized));
            }

            await _permissionService.EnsureCanGrantPermissionsAsync(actingUserId, request.GetDecryptedDirectPermissions());
        }

        var result = await _userService.CreateUserAsync(request);
        return CreatedAtAction(nameof(GetUserById), new { id = result.Id }, ApiResponse<UserDetailsDto>.SuccessResult(result, "User created successfully.", StatusCodes.Status201Created));
    }

    [HttpPut("profile")]
    [ProducesResponseType(typeof(ApiResponse<UserDetailsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateMyProfile([FromBody] UpdateMyProfileDto request)
    {
        var targetId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(targetId))
        {
            return Unauthorized(ApiResponse.Fail("User is not authenticated.", statusCode: StatusCodes.Status401Unauthorized));
        }

        // M2: changing the password, e-mail or username needs the current password, so a stolen
        // token alone cannot take over the account.
        var me = await _userService.GetUserByIdAsync(targetId);
        if (ChangesSignInDetails(me, request.Password, request.Email, request.UserName))
        {
            await _userService.VerifyCurrentPasswordAsync(targetId, request.GetDecryptedCurrentPassword());
        }

        // Map to UpdateUserDto with Role explicitly null - regular users can never modify their own role
        var updateDto = new UpdateUserDto
        {
            FullName = request.FullName,
            UserName = request.UserName,
            Email = request.Email,
            PhoneNumber = request.PhoneNumber,
            Password = request.Password,
            Role = null
        };

        var result = await _userService.UpdateUserAsync(targetId, updateDto);
        return Ok(ApiResponse<UserDetailsDto>.SuccessResult(result, "Profile updated successfully."));
    }

    [HttpPut("{id}")]
    [HasPermission("Users.Edit")]
    [ProducesResponseType(typeof(ApiResponse<UserDetailsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateUser(string id, [FromBody] UpdateUserDto request)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var targetId = id.Equals("me", StringComparison.OrdinalIgnoreCase) ? currentUserId : id;
        if (string.IsNullOrEmpty(targetId))
        {
            return Unauthorized(ApiResponse.Fail("User is not authenticated.", statusCode: StatusCodes.Status401Unauthorized));
        }

        // An administrator can only update their own password; they cannot modify another user's password after account creation.
        if (!string.IsNullOrWhiteSpace(request.Password) && targetId != currentUserId)
        {
            return BadRequest(ApiResponse.Fail("Administrators can only update their own password. You cannot modify another user's password after account creation.", statusCode: StatusCodes.Status400BadRequest));
        }

        if (RequireAdminForHeadRole(request.Role) is { } headDenied)
        {
            return headDenied;
        }

        if (targetId == currentUserId)
        {
            var me = await _userService.GetUserByIdAsync(targetId);
            if (ChangesSignInDetails(me, request.Password, request.Email, request.UserName))
            {
                await _userService.VerifyCurrentPasswordAsync(targetId, request.GetDecryptedCurrentPassword());
            }
        }

        var module = GetManagedModule();
        if (module.HasValue)
        {
            var existing = await _userService.GetUserByIdAsync(targetId);
            if (!IsRoleManageable(existing.Role, module.Value.Roles))
            {
                return ModuleScopeViolation(module.Value.Label);
            }
            if (request.Role.HasValue && !module.Value.Roles.Contains(request.Role.Value))
            {
                return ModuleScopeViolation(module.Value.Label);
            }
        }

        var result = await _userService.UpdateUserAsync(targetId, request);
        return Ok(ApiResponse<UserDetailsDto>.SuccessResult(result, "User profile updated successfully."));
    }

    [HttpPut("{id}/password")]
    [HasPermission("Users.Edit")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(string id, [FromBody] ChangePasswordDto request)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var targetId = id.Equals("me", StringComparison.OrdinalIgnoreCase) ? currentUserId : id;
        if (string.IsNullOrEmpty(targetId))
        {
            return Unauthorized(ApiResponse.Fail("User is not authenticated.", statusCode: StatusCodes.Status401Unauthorized));
        }

        // An administrator can only update their own password; they cannot modify another user's password after account creation.
        if (targetId != currentUserId)
        {
            return BadRequest(ApiResponse.Fail("Administrators can only update their own password. You cannot modify another user's password after account creation.", statusCode: StatusCodes.Status400BadRequest));
        }

        await _userService.VerifyCurrentPasswordAsync(targetId, request.GetDecryptedCurrentPassword());
        await _userService.ChangePasswordAsync(targetId, request);
        return Ok(ApiResponse.Ok("User password changed successfully."));
    }

    [HttpPut("{id}/status")]
    [HasPermission("Users.Edit")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ToggleStatus(string id, [FromQuery] bool isActive)
    {
        var module = GetManagedModule();
        if (module.HasValue)
        {
            var existing = await _userService.GetUserByIdAsync(id);
            if (!IsRoleManageable(existing.Role, module.Value.Roles))
            {
                return ModuleScopeViolation(module.Value.Label);
            }
        }

        await _userService.ToggleUserStatusAsync(id, isActive);
        var statusText = isActive ? "activated" : "deactivated";
        return Ok(ApiResponse.Ok($"User {statusText} successfully."));
    }

    [HttpPut("{id}/roles")]
    [HasPermission("Users.ManageRoles")]
    [ProducesResponseType(typeof(ApiResponse<UserDetailsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateRoles(string id, [FromBody] UpdateUserRolesDto request)
    {
        var requestedRoleForHeadCheck = request.Roles?.FirstOrDefault() ?? request.Role?.ToString();
        if (!string.IsNullOrWhiteSpace(requestedRoleForHeadCheck) &&
            Enum.TryParse<UserRole>(requestedRoleForHeadCheck, true, out var requestedRoleValue) &&
            RequireAdminForHeadRole(requestedRoleValue) is { } headDenied)
        {
            return headDenied;
        }

        var module = GetManagedModule();
        if (module.HasValue)
        {
            var existing = await _userService.GetUserByIdAsync(id);
            if (!IsRoleManageable(existing.Role, module.Value.Roles))
            {
                return ModuleScopeViolation(module.Value.Label);
            }

            var requestedRoleName = request.Roles?.FirstOrDefault() ?? request.Role?.ToString();
            if (!string.IsNullOrWhiteSpace(requestedRoleName) &&
                !IsRoleInScope(requestedRoleName, module.Value.Roles))
            {
                return ModuleScopeViolation(module.Value.Label);
            }
        }

        var result = await _userService.UpdateUserRolesAsync(id, request);
        return Ok(ApiResponse<UserDetailsDto>.SuccessResult(result, "User roles updated successfully."));
    }

    [HttpGet("{id}/permissions")]
    [ProducesResponseType(typeof(ApiResponse<UserPermissionsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserPermissions(string id)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(currentUserId))
        {
            return Unauthorized(ApiResponse.Fail("User is not authenticated.", statusCode: StatusCodes.Status401Unauthorized));
        }

        var targetId = id.Equals("me", StringComparison.OrdinalIgnoreCase) ? currentUserId : id;

        if (targetId != currentUserId)
        {
            if (!await _permissionService.HasPermissionAsync(currentUserId, "Users.View"))
            {
                return Forbidden("You do not have permission to view other users' permissions.");
            }

            var module = GetManagedModule();
            if (module.HasValue)
            {
                var existing = await _userService.GetUserByIdAsync(targetId);
                if (!IsRoleInScope(existing.Role, module.Value.Roles))
                {
                    return ModuleScopeViolation(module.Value.Label);
                }
            }
        }

        var permissions = await _permissionService.GetUserPermissionsAsync(targetId);
        return Ok(ApiResponse<UserPermissionsDto>.SuccessResult(permissions));
    }

    [HttpPut("{id}/permissions")]
    [HasPermission("Users.ManagePermissions")]
    [ProducesResponseType(typeof(ApiResponse<UserPermissionsDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateUserPermissions(string id, [FromBody] UpdateUserPermissionsDto request)
    {
        var actingUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(actingUserId))
        {
            return Unauthorized(ApiResponse.Fail("User is not authenticated.", statusCode: StatusCodes.Status401Unauthorized));
        }

        var module = GetManagedModule();
        if (module.HasValue)
        {
            var existing = await _userService.GetUserByIdAsync(id);
            if (!IsRoleManageable(existing.Role, module.Value.Roles))
            {
                return ModuleScopeViolation(module.Value.Label);
            }
        }

        // The service refuses self-grants, "*", unknown ids and permissions the caller does not hold.
        var decryptedPermissions = request.GetDecryptedPermissions();
        await _permissionService.SetUserDirectPermissionsAsync(actingUserId, id, decryptedPermissions);
        var permissions = await _permissionService.GetUserPermissionsAsync(id);
        return Ok(ApiResponse<UserPermissionsDto>.SuccessResult(permissions, "User direct permissions updated successfully."));
    }

    [HttpDelete("{id}")]
    [HasPermission("Users.Delete")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> DeleteUser(string id)
    {
        var module = GetManagedModule();
        if (module.HasValue)
        {
            var existing = await _userService.GetUserByIdAsync(id);
            if (!IsRoleManageable(existing.Role, module.Value.Roles))
            {
                return ModuleScopeViolation(module.Value.Label);
            }
        }

        await _userService.DeleteUserAsync(id);
        return Ok(ApiResponse.Ok("User deactivated successfully."));
    }
}
