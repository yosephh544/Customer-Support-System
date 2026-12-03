using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Implementation.DTO.Common;
using Implementation.Helpers;
using Infrustructure.Enums;

namespace Implementation.DTO.UserMgt;

public class UserSummaryDto
{
    public string Id { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Role { get; set; } = string.Empty;
    public Guid? OrganizationId { get; set; }
    public string? OrganizationName { get; set; }
    public List<string> Roles => string.IsNullOrEmpty(Role) ? new() : new() { Role };
}

public class UserDetailsDto : UserSummaryDto
{
    public List<string> DirectPermissions { get; set; } = new();
    public List<string> EffectivePermissions { get; set; } = new();
}

public class CreateUserDto
{
    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Username is required.")]
    [MaxLength(100)]
    public string UserName { get; set; } = string.Empty;

    [EmailAddress]
    public string? Email { get; set; }

    [Required]
    [MinLength(PasswordRules.MinimumLength, ErrorMessage = PasswordRules.Description)]
    public string Password { get; set; } = string.Empty;

    [Phone]
    public string? PhoneNumber { get; set; }

    public UserRole Role { get; set; } = UserRole.SupportAgent;

    public Guid? OrganizationId { get; set; }

    public List<string>? Roles { get; set; }

    public List<string> DirectPermissions { get; set; } = new();

    public string GetDecryptedPassword() => SecurityHelper.DecryptIfEncrypted(Password);

    public List<string> GetDecryptedDirectPermissions() => SecurityHelper.DecryptList(DirectPermissions);
}

public class UpdateUserDto
{
    private Guid? _organizationId;

    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    public string? UserName { get; set; }

    [EmailAddress]
    public string? Email { get; set; }

    [Phone]
    public string? PhoneNumber { get; set; }

    public UserRole? Role { get; set; }

    public string? Password { get; set; }

    /// <summary>Required (M2) when the caller changes their own password, e-mail or username.</summary>
    public string? CurrentPassword { get; set; }

    public string GetDecryptedCurrentPassword() => string.IsNullOrEmpty(CurrentPassword) ? string.Empty : SecurityHelper.DecryptIfEncrypted(CurrentPassword);

    public bool IsActive { get; set; } = true;

    public Guid? OrganizationId
    {
        get => _organizationId;
        set
        {
            _organizationId = value;
            OrganizationIdSpecified = true;
        }
    }

    [JsonIgnore]
    public bool OrganizationIdSpecified { get; private set; }

    public string GetDecryptedPassword() => string.IsNullOrEmpty(Password) ? string.Empty : SecurityHelper.DecryptIfEncrypted(Password);
}

public class ChangePasswordDto
{
    [Required(ErrorMessage = "New password is required.")]
    [MinLength(PasswordRules.MinimumLength, ErrorMessage = PasswordRules.Description)]
    public string NewPassword { get; set; } = string.Empty;

    /// <summary>Required (M2): the caller's current password.</summary>
    public string? CurrentPassword { get; set; }

    public string GetDecryptedPassword() => SecurityHelper.DecryptIfEncrypted(NewPassword);

    public string GetDecryptedCurrentPassword() => string.IsNullOrEmpty(CurrentPassword) ? string.Empty : SecurityHelper.DecryptIfEncrypted(CurrentPassword);
}

public class UpdateMyProfileDto
{
    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    public string? UserName { get; set; }

    [EmailAddress]
    public string? Email { get; set; }

    [Phone]
    public string? PhoneNumber { get; set; }

    public string? Password { get; set; }

    /// <summary>Required (M2) when changing the password, e-mail or username.</summary>
    public string? CurrentPassword { get; set; }

    public string GetDecryptedPassword() => string.IsNullOrEmpty(Password) ? string.Empty : SecurityHelper.DecryptIfEncrypted(Password);

    public string GetDecryptedCurrentPassword() => string.IsNullOrEmpty(CurrentPassword) ? string.Empty : SecurityHelper.DecryptIfEncrypted(CurrentPassword);
}

public class UpdateUserRolesDto
{
    public UserRole? Role { get; set; }
    public List<string>? Roles { get; set; }
}

public class UserFilterRequest : PaginationRequest
{
    public string? Role { get; set; }
    public List<string>? Roles { get; set; }
    public bool? IsActive { get; set; }
}

