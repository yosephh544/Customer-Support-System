using System.ComponentModel.DataAnnotations;
using Implementation.DTO.Common;
using Infrustructure.Enums;

namespace Implementation.DTO.Commercial;

public class ClientAccountDto
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
    public Guid ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;

    public string? RelationshipManagerUserId { get; set; }
    public string? RelationshipManagerName { get; set; }

    public AccountHealth Health { get; set; }
    public string HealthName => Health.ToString();
    public DateTime? LastFollowUpAt { get; set; }
    public DateOnly? NextFollowUpDate { get; set; }
    public bool IsFollowUpDue { get; set; }

    /// <summary>End date of the current support contract for this project, if there is one.</summary>
    public DateOnly? ContractEndDate { get; set; }

    public PromotionStatus PromotionStatus { get; set; }
    public string PromotionStatusName => PromotionStatus.ToString();

    public DateTime CreatedAt { get; set; }

    public List<ClientFollowUpDto> FollowUps { get; set; } = new();
}

public class ClientFollowUpDto
{
    public Guid Id { get; set; }
    public string RecordedByUserId { get; set; } = string.Empty;
    public string? RecordedByName { get; set; }
    public string Channel { get; set; } = string.Empty;
    public AccountHealth Health { get; set; }
    public string HealthName => Health.ToString();
    public string Notes { get; set; } = string.Empty;
    public DateOnly? NextFollowUpDate { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ClientAccountFilterRequest : PaginationRequest
{
    public string? RelationshipManagerUserId { get; set; }
    public AccountHealth? Health { get; set; }
    public bool DueOnly { get; set; }
    public bool UnassignedOnly { get; set; }
}

public class AssignRelationshipManagerDto
{
    /// <summary>An active Customer Relations user, or empty to unassign.</summary>
    public string? RelationshipManagerUserId { get; set; }
}

public class CreateClientFollowUpDto
{
    [Required]
    [MaxLength(30)]
    public string Channel { get; set; } = "Call";

    public AccountHealth Health { get; set; } = AccountHealth.Healthy;

    [Required]
    [MaxLength(2000)]
    public string Notes { get; set; } = string.Empty;

    public DateOnly? NextFollowUpDate { get; set; }
}

/// <summary>Customer Relations spotted a new project the customer wants: hand it to Sales as a lead.</summary>
public class ReferNewProjectDto
{
    /// <summary>A catalog project the customer does not use yet. Leave empty for something not in the catalog.</summary>
    public Guid? ProjectId { get; set; }

    [Required]
    [MaxLength(1500)]
    public string Notes { get; set; } = string.Empty;

    [Range(0, 1000000000)]
    public decimal EstimatedValueETB { get; set; }
}

/// <summary>What Social Media sees: a customer and project it may feature. No contract or health details.</summary>
public class ClientShowcaseDto
{
    public Guid AccountId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string? ProjectDescription { get; set; }
    public PromotionStatus PromotionStatus { get; set; }
    public string PromotionStatusName => PromotionStatus.ToString();
    public string? PromotionNotes { get; set; }
    public string? PromotionUrl { get; set; }
    public DateTime? PromotionUpdatedAt { get; set; }
}

public class UpdateShowcaseDto
{
    /// <summary>InProgress, Published or Declined.</summary>
    public PromotionStatus Status { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    /// <summary>Link to the published post (https). Required when Status is Published.</summary>
    [MaxLength(500)]
    public string? Url { get; set; }
}
