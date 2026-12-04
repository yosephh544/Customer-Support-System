using System.ComponentModel.DataAnnotations;
using Implementation.DTO.Common;
using Infrustructure.Enums;

namespace Implementation.DTO.Commercial;

public class LeadDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string OrganizationName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;

    public LeadSource Source { get; set; }
    public string SourceName => Source.ToString();

    public LeadStage Stage { get; set; }
    public string StageName => Stage.ToString();

    public Guid? CampaignId { get; set; }
    public string? CampaignTitle { get; set; }

    public decimal EstimatedValueETB { get; set; }
    public string? InterestedModules { get; set; }
    public string? Notes { get; set; }
    public string? LostReason { get; set; }

    public string? AssignedSalesUserId { get; set; }
    public string? AssignedSalesUserName { get; set; }

    public Guid? ConvertedOrganizationId { get; set; }
    public DateTime? ConvertedDate { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>Set when this is a new project for an organization that is already a customer.</summary>
    public Guid? ExistingOrganizationId { get; set; }
    public bool IsExistingCustomer => ExistingOrganizationId.HasValue;

    /// <summary>The catalog project the prospect wants, if it is one we already deliver.</summary>
    public Guid? ProjectId { get; set; }
    public string? ProjectName { get; set; }
}

public class CreateLeadDto
{
    [Required]
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string OrganizationName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string PhoneNumber { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Region { get; set; } = "Addis Ababa";

    public LeadSource Source { get; set; } = LeadSource.DirectReferral;

    public Guid? CampaignId { get; set; }

    [Range(0, 1000000000, ErrorMessage = "Estimated value must be non-negative.")]
    public decimal EstimatedValueETB { get; set; } = 0m;

    [MaxLength(500)]
    public string? InterestedModules { get; set; }

    [MaxLength(2000)]
    public string? Notes { get; set; }

    public string? AssignedSalesUserId { get; set; }

    /// <summary>For a new project at an existing customer. Leave empty for a new organization.</summary>
    public Guid? ExistingOrganizationId { get; set; }

    /// <summary>Optional: a catalog project the prospect wants. It must not be one the organization already uses.</summary>
    public Guid? ProjectId { get; set; }
}

public class UpdateLeadDto
{
    [Required]
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string OrganizationName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string PhoneNumber { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Region { get; set; } = "Addis Ababa";

    public LeadSource Source { get; set; }

    public LeadStage Stage { get; set; }

    public Guid? CampaignId { get; set; }

    [Range(0, 1000000000, ErrorMessage = "Estimated value must be non-negative.")]
    public decimal EstimatedValueETB { get; set; }

    [MaxLength(500)]
    public string? InterestedModules { get; set; }

    [MaxLength(2000)]
    public string? Notes { get; set; }

    [MaxLength(500)]
    public string? LostReason { get; set; }

    public string? AssignedSalesUserId { get; set; }

    public Guid? ExistingOrganizationId { get; set; }

    public Guid? ProjectId { get; set; }
}

public class LeadFilterRequest : PaginationRequest
{
    public LeadStage? Stage { get; set; }
    public LeadSource? Source { get; set; }
    public Guid? CampaignId { get; set; }
    public string? Region { get; set; }
    public string? AssignedSalesUserId { get; set; }

    /// <summary>Set by the API for Social Media: only leads that came in through marketing channels.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool MarketingSourcesOnly { get; set; }
}

public class LeadPipelineSummaryDto
{
    public int TotalLeads { get; set; }
    public decimal TotalPipelineValueETB { get; set; }
    public decimal WonRevenueETB { get; set; }
    public double WinRatePercentage { get; set; }
    public Dictionary<string, int> StageCounts { get; set; } = new();
    public Dictionary<string, decimal> StageValuesETB { get; set; } = new();
    public Dictionary<string, int> SourceDistribution { get; set; } = new();
}

public class ConvertLeadDto
{
    public int SupportWindowMonths { get; set; } = 12;
    public string? PrimarySupportSpecialistUserId { get; set; }
    public List<Guid> ServiceCatalogItemIds { get; set; } = new();
    public DateOnly ContractStartDate { get; set; }
    public DateOnly ContractEndDate { get; set; }

    /// <summary>Deliver a project we already have in the catalog. Leave empty to register a new project.</summary>
    public Guid? ExistingProjectId { get; set; }

    /// <summary>Name for a new project. Defaults to "{Organization} - Enterprise Suite".</summary>
    [MaxLength(150)]
    public string? NewProjectName { get; set; }

    /// <summary>The Customer Relations officer who follows the customer after the sale.</summary>
    public string? RelationshipManagerUserId { get; set; }

    /// <summary>The customer agreed that Social Media may feature them and the project.</summary>
    public bool CustomerAgreedToShowcase { get; set; }
}

public class ConvertLeadResultDto
{
    public Guid OrganizationId { get; set; }
    public string OrganizationName { get; set; } = string.Empty;
    public Guid ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public Guid ContactPersonId { get; set; }
    public string ContactPersonName { get; set; } = string.Empty;
    public int ModulesProvisionedCount { get; set; }
    public bool IsExistingCustomer { get; set; }
    public Guid ClientAccountId { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class PublicLeadSubmissionDto
{
    [Required]
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string OrganizationName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string PhoneNumber { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Region { get; set; } = "Addis Ababa";

    [MaxLength(500)]
    public string? InterestedModules { get; set; }

    [MaxLength(2000)]
    public string? Notes { get; set; }

    public Guid? CampaignId { get; set; }
}

/// <summary>Someone a won deal can be handed to. Only what the conversion form needs.</summary>
public class HandoverStaffDto
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public string RoleName => Role.ToString();
}
