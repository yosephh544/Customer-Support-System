namespace Infrustructure.Models;

public class OrganizationServiceSubscription
{
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public Guid ServiceCatalogItemId { get; set; }
    public ServiceCatalogItem ServiceCatalogItem { get; set; } = null!;

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}
