namespace Infrustructure.Models;

public class OrganizationProject
{
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public Guid ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}
