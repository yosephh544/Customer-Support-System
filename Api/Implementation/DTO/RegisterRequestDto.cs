using Implementation.Helpers;
using System.ComponentModel.DataAnnotations;
using Infrustructure.Enums;

namespace Implementation.DTO;

public class RegisterRequestDto
{
    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MinLength(PasswordRules.MinimumLength)]
    public string Password { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.SupportAgent;
}

