using System.ComponentModel.DataAnnotations;
using Infrustructure.Enums;

namespace Infrustructure.Models;

public class Project : BaseEntity
{
    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    public ProjectStatus Status { get; set; } = ProjectStatus.Active;

    public bool IsActive { get; set; } = true;

    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }

    public int SupportWindowMonths { get; set; } = 12;

    [MaxLength(120)]
    public string? ContactPersonName { get; set; }

    [MaxLength(30)]
    public string? ContactPersonPhone { get; set; }

    [MaxLength(120)]
    public string? SecondaryContactPersonName { get; set; }

    [MaxLength(30)]
    public string? SecondaryContactPersonPhone { get; set; }

    // Navigation Properties
    public ICollection<Organization> Organizations { get; set; } = new List<Organization>();
    public ICollection<OrganizationContract> Contracts { get; set; } = new List<OrganizationContract>();
    public ICollection<ProjectModule> ProjectModules { get; set; } = new List<ProjectModule>();
    public ICollection<ContactPerson> ContactPersons { get; set; } = new List<ContactPerson>();
    public ICollection<SupportAssignment> SupportAssignments { get; set; } = new List<SupportAssignment>();
}

