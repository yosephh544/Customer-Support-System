using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Infrustructure.Enums;

namespace Infrustructure.Models;

/// <summary>A record of one Customer Relations check-in with a customer about a project.</summary>
public class ClientFollowUp : BaseEntity
{
    public Guid ClientAccountId { get; set; }

    [Required]
    public string RecordedByUserId { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Channel { get; set; } = "Call";

    public AccountHealth Health { get; set; }

    [Required]
    [MaxLength(2000)]
    public string Notes { get; set; } = string.Empty;

    public DateOnly? NextFollowUpDate { get; set; }

    [ForeignKey(nameof(ClientAccountId))]
    public ClientAccount ClientAccount { get; set; } = null!;

    [ForeignKey(nameof(RecordedByUserId))]
    public ApplicationUser RecordedByUser { get; set; } = null!;
}
