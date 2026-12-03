using System.Security.Cryptography;
using System.Text;

namespace Implementation.Helpers;

/// <summary>Custom claim types written into issued JWTs.</summary>
public static class TokenClaimTypes
{
    /// <summary>
    /// A fingerprint of the user's password hash at sign-in. It changes whenever the password changes,
    /// which revokes every token issued before (M1). The Identity SecurityStamp column is not stored in
    /// this database, so the password hash is used instead.
    /// </summary>
    public const string PasswordVersion = "pwv";

    public static string PasswordFingerprint(string? passwordHash)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash ?? string.Empty));
        return Convert.ToHexString(bytes, 0, 12);
    }
}

/// <summary>Names of the ASP.NET rate-limiting policies registered in Program.cs.</summary>
public static class RateLimitPolicies
{
    public const string Login = "login";
    public const string PublicForm = "public-form";
}

/// <summary>Password rules shared by Identity options and request validation.</summary>
public static class PasswordRules
{
    public const int MinimumLength = 10;

    public const string Description = "Passwords must be at least 10 characters and include an uppercase letter, a lowercase letter and a digit.";
}
