namespace Implementation.Helpers;

/// <summary>
/// One-time credentials for the first administrator. Used only when the database has no active
/// Admin user. Supply them through environment variables or user secrets, never in a committed file:
/// BootstrapAdmin__UserName, BootstrapAdmin__Email, BootstrapAdmin__Password.
/// </summary>
public class BootstrapAdminSettings
{
    public const string SectionName = "BootstrapAdmin";

    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FullName { get; set; } = "System Admin";
}
