namespace Infrustructure.Enums;

public enum UserRole
{
    Admin = 1,
    Director = 2,
    SupportHead = 3,
    SupportAgent = 4,
    Customer = 5,
    MarketingHead = 6,
    SocialMedia = 7,
    Sales = 8,
    CustomerRelations = 9
}

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Director = "Director";
    public const string SupportHead = "SupportHead";
    public const string SupportAgent = "SupportAgent";
    public const string Customer = "Customer";
    public const string MarketingHead = "MarketingHead";
    public const string SocialMedia = "SocialMedia";
    public const string Sales = "Sales";
    public const string CustomerRelations = "CustomerRelations";

    public const string InternalStaff = Admin + "," + Director + "," + MarketingHead + "," + SupportHead;

    public static readonly IReadOnlyList<string> All = new[]
    {
        Admin, Director, MarketingHead, Sales, SocialMedia, CustomerRelations,
        SupportHead, SupportAgent, Customer
    };
}
