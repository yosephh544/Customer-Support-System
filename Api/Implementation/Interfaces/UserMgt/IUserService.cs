using Implementation.DTO.Common;
using Implementation.DTO.UserMgt;
using Implementation.Helpers;

namespace Implementation.Interfaces.UserMgt;

public interface IUserService
{
    Task<PagedResult<UserSummaryDto>> GetUsersAsync(UserFilterRequest filter);
    Task<UserDetailsDto> GetUserByIdAsync(string id);
    Task<UserDetailsDto> CreateUserAsync(CreateUserDto request);
    Task<UserDetailsDto> UpdateUserAsync(string id, UpdateUserDto request);
    Task<bool> ChangePasswordAsync(string id, ChangePasswordDto request);
    Task<bool> ToggleUserStatusAsync(string id, bool isActive);
    Task<UserDetailsDto> UpdateUserRolesAsync(string id, UpdateUserRolesDto request);
    Task DeleteUserAsync(string id);
    Task EnsureAdminUserAsync(BootstrapAdminSettings settings);

    /// <summary>Throws a 400 unless <paramref name="currentPassword"/> is the user's current password (M2).</summary>
    Task VerifyCurrentPasswordAsync(string userId, string? currentPassword);
}

