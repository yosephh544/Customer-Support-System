using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Infrustructure.Enums;

namespace Infrustructure.Models;

/// <summary>
/// One organization using one project, owned by Customer Relations after Sales closes the deal.
/// Customer Relations follows up on how the project is going; Social Media may feature it with consent.
/// </summary>
public class ClientAccount : BaseEntity
{
    public Guid OrganizationId { get; set; }

    public Guid ProjectId { get; set; }

    /// <summary>The Customer Relations officer who follows this account.</summary>
    public string? RelationshipManagerUserId { get; set; }

    /// <summary>The won lead this account came from, when Sales converted it.</summary>
    public Guid? SourceLeadId { get; set; }

    public AccountHealth Health { get; set; } = AccountHealth.NotAssessed;

    public DateTime? LastFollowUpAt { get; set; }

    public DateOnly? NextFollowUpDate { get; set; }

    public PromotionStatus PromotionStatus { get; set; } = PromotionStatus.NotRequested;

    [MaxLength(500)]
    public string? PromotionNotes { get; set; }

    [MaxLength(500)]
    public string? PromotionUrl { get; set; }

    public DateTime? PromotionUpdatedAt { get; set; }

    public bool IsActive { get; set; } = true;

    [ForeignKey(nameof(OrganizationId))]
    public Organization Organization { get; set; } = null!;

    [ForeignKey(nameof(ProjectId))]
    public Project Project { get; set; } = null!;

    [ForeignKey(nameof(RelationshipManagerUserId))]
    public ApplicationUser? RelationshipManager { get; set; }

    public ICollection<ClientFollowUp> FollowUps { get; set; } = new List<ClientFollowUp>();
}
