using System.ComponentModel.DataAnnotations;
using Implementation.DTO.Common;
using Implementation.DTO.Projects;
using Infrustructure.Enums;

namespace Implementation.DTO.Organizations;

public class OrganizationSummaryDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public int ProjectCount { get; set; }
    public List<Guid> ProjectIds { get; set; } = new();
    public List<Guid> ServiceCatalogItemIds { get; set; } = new();
    public List<string> ServiceNames { get; set; } = new();
    public Guid? CurrentContractId { get; set; }
    public DateOnly? ContractStartDate { get; set; }
    public DateOnly? ContractEndDate { get; set; }
    public string? ContractFileName { get; set; }
    public OrganizationContractStatus? ContractStatus { get; set; }
    public int ContractCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class ServiceCatalogItemDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
}

public class CreateServiceCatalogItemDto
{
    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }
}

public class UpdateServiceCatalogItemDto : CreateServiceCatalogItemDto
{
    public bool IsActive { get; set; }
}

public class OrganizationDetailsDto : OrganizationSummaryDto
{
    public List<ProjectSummaryDto> Projects { get; set; } = new();
    public List<ProjectContractDto> ProjectContracts { get; set; } = new();
}

public class ProjectContractDto
{
    public Guid ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public Guid? CurrentContractId { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string? DocumentFileName { get; set; }
    public OrganizationContractStatus? Status { get; set; }
}

public class CreateOrganizationDto
{
    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    [MaxLength(100)]
    [EmailAddress]
    public string? Email { get; set; }

    [MaxLength(30)]
    [Phone]
    public string? Phone { get; set; }

    [MaxLength(250)]
    public string? Address { get; set; }

    public List<Guid> ProjectIds { get; set; } = new();
    public List<Guid> ServiceCatalogItemIds { get; set; } = new();
}

public class UpdateOrganizationDto
{
    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    [MaxLength(100)]
    [EmailAddress]
    public string? Email { get; set; }

    [MaxLength(30)]
    [Phone]
    public string? Phone { get; set; }

    [MaxLength(250)]
    public string? Address { get; set; }

    public List<Guid>? ServiceCatalogItemIds { get; set; }
}

public class ProjectContractRequest
{
    public Guid ProjectId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public ContractDocumentData Document { get; set; } = new();
}

public class RenewOrganizationContractDto
{
    [Required]
    public DateOnly ContractStartDate { get; set; }

    [Required]
    public DateOnly ContractEndDate { get; set; }
}

public class ContractDocumentData
{
    public byte[] Content { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
}

public class ContractDocumentDto : ContractDocumentData
{
    public Guid ContractId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
}

public class OrganizationContractDto
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string DocumentFileName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public class OrganizationFilterRequest : PaginationRequest
{
    public bool? IsActive { get; set; }
}

