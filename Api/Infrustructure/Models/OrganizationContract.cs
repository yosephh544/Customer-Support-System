using System.ComponentModel.DataAnnotations;
using Infrustructure.Enums;

namespace Infrustructure.Models;

public class OrganizationContract : BaseEntity
{
    public Guid OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public Guid ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    [Required]
    [MaxLength(255)]
    public string DocumentFileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string DocumentContentType { get; set; } = string.Empty;

    public byte[] DocumentData { get; set; } = Array.Empty<byte>();

    public OrganizationContractStatus Status { get; set; } = OrganizationContractStatus.Current;

    public bool IsActive { get; set; } = true;

    public DateTime? RenewalNoticeSentAt { get; set; }
}
