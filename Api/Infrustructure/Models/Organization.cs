using System.ComponentModel.DataAnnotations;
using Infrustructure.Enums;

namespace Infrustructure.Models;

public class Organization : BaseEntity
{
    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    [MaxLength(100)]
    public string? Email { get; set; }

    [MaxLength(30)]
    public string? Phone { get; set; }

    [MaxLength(250)]
    public string? Address { get; set; }

    // Navigation Properties
    public ICollection<Project> Projects { get; set; } = new List<Project>();
    public ICollection<ContactPerson> ContactPersons { get; set; } = new List<ContactPerson>();
    public ICollection<OrganizationServiceSubscription> ServiceSubscriptions { get; set; } = new List<OrganizationServiceSubscription>();
    public ICollection<OrganizationContract> Contracts { get; set; } = new List<OrganizationContract>();
}

