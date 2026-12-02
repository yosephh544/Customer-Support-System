using System.ComponentModel.DataAnnotations;

namespace Infrustructure.Models;

public class ServiceCatalogItem : BaseEntity
{
    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<OrganizationServiceSubscription> Subscriptions { get; set; } = new List<OrganizationServiceSubscription>();
}
