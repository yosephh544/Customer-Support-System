using Api.Authorization;
using Api.Helpers;
using Implementation.DTO.Common;
using Implementation.DTO.Organizations;
using Implementation.Exceptions;
using Implementation.Interfaces.Organizations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Organizations;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrganizationsController : ControllerBase
{
    private readonly IOrganizationService _organizationService;

    public OrganizationsController(IOrganizationService organizationService)
    {
        _organizationService = organizationService;
    }

    [HttpGet]
    [HasPermission("Organizations.View")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<OrganizationSummaryDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOrganizations([FromQuery] OrganizationFilterRequest filter)
    {
        var result = await _organizationService.GetOrganizationsAsync(filter);
        return Ok(ApiResponse<PagedResult<OrganizationSummaryDto>>.SuccessResult(result));
    }

    [HttpGet("{id:guid}")]
    [HasPermission("Organizations.View")]
    [ProducesResponseType(typeof(ApiResponse<OrganizationDetailsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrganizationById(Guid id)
    {
        var result = await _organizationService.GetOrganizationByIdAsync(id);
        return Ok(ApiResponse<OrganizationDetailsDto>.SuccessResult(result));
    }

    [HttpPost]
    [HasPermission("Organizations.Create")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public IActionResult CreateOrganization()
    {
        return BadRequest(ApiResponse.Fail(
            "A contract document and coverage dates are required. Use the multipart /api/organizations/with-contract endpoint.",
            statusCode: StatusCodes.Status400BadRequest));
    }

    [HttpPost("with-contract")]
    [HasPermission("Organizations.Create")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(64 * 1024 * 1024)]
    [ProducesResponseType(typeof(ApiResponse<OrganizationDetailsDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateOrganizationWithContract(
        [FromForm] CreateOrganizationWithContractDto request)
    {
        var contracts = new List<ProjectContractRequest>();
        foreach (var contract in request.Contracts)
        {
            if (contract.Document == null)
            {
                throw new BadRequestException("Provide a contract document for every selected project.");
            }

            contracts.Add(new ProjectContractRequest
            {
                ProjectId = contract.ProjectId,
                StartDate = contract.StartDate,
                EndDate = contract.EndDate,
                Document = await ContractDocumentReader.ReadAsync(contract.Document)
            });
        }

        var result = await _organizationService.CreateOrganizationWithContractAsync(request, contracts);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<OrganizationDetailsDto>.SuccessResult(result, "Organization and project contracts created successfully.", StatusCodes.Status201Created));
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Organizations.Edit")]
    [ProducesResponseType(typeof(ApiResponse<OrganizationDetailsDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateOrganization(Guid id, [FromBody] UpdateOrganizationDto request)
    {
        var result = await _organizationService.UpdateOrganizationAsync(id, request);
        return Ok(ApiResponse<OrganizationDetailsDto>.SuccessResult(result, "Organization updated successfully."));
    }

    [HttpPost("{id:guid}/projects")]
    [HasPermission("Organizations.Edit")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [ProducesResponseType(typeof(ApiResponse<OrganizationDetailsDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> AddOrganizationProject(
        Guid id,
        [FromForm] Guid projectId,
        [FromForm] RenewOrganizationContractDto request,
        [FromForm] IFormFile contractDocument)
    {
        var document = await ContractDocumentReader.ReadAsync(contractDocument);
        var result = await _organizationService.AddOrganizationProjectAsync(id, projectId, request, document);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<OrganizationDetailsDto>.SuccessResult(result, "Project and contract added to the organization.", StatusCodes.Status201Created));
    }

    [HttpDelete("{id:guid}/projects/{projectId:guid}")]
    [HasPermission("Organizations.Edit")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveOrganizationProject(Guid id, Guid projectId)
    {
        await _organizationService.RemoveOrganizationProjectAsync(id, projectId);
        return Ok(ApiResponse.SuccessResult("Project and its contracts were removed from the organization."));
    }

    [HttpPost("{id:guid}/projects/{projectId:guid}/contracts")]
    [HasPermission("Organizations.Edit")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [ProducesResponseType(typeof(ApiResponse<OrganizationContractDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RenewContract(
        Guid id,
        Guid projectId,
        [FromForm] RenewOrganizationContractDto request,
        [FromForm] IFormFile contractDocument)
    {
        var document = await ContractDocumentReader.ReadAsync(contractDocument);
        var result = await _organizationService.RenewContractAsync(id, projectId, request, document);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<OrganizationContractDto>.SuccessResult(result, "Project contract renewed successfully.", StatusCodes.Status201Created));
    }

    [HttpGet("{id:guid}/contracts/{contractId:guid}/document")]
    [HasPermission("Organizations.View")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetContractDocument(Guid id, Guid contractId)
    {
        var document = await _organizationService.GetContractDocumentAsync(id, contractId);
        return File(document.Content, document.ContentType, document.FileName);
    }

    [HttpGet("service-catalog")]
    [HasPermission("ServiceCatalog.View")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ServiceCatalogItemDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetServiceCatalog([FromQuery] bool includeInactive = false)
    {
        var result = await _organizationService.GetServiceCatalogAsync(includeInactive);
        return Ok(ApiResponse<IReadOnlyList<ServiceCatalogItemDto>>.SuccessResult(result));
    }

    [HttpPost("service-catalog")]
    [HasPermission("ServiceCatalog.Manage")]
    [ProducesResponseType(typeof(ApiResponse<ServiceCatalogItemDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateServiceCatalogItem([FromBody] CreateServiceCatalogItemDto request)
    {
        var result = await _organizationService.CreateServiceCatalogItemAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<ServiceCatalogItemDto>.SuccessResult(result, "Service catalog item created successfully.", StatusCodes.Status201Created));
    }

    [HttpPut("service-catalog/{catalogItemId:guid}")]
    [HasPermission("ServiceCatalog.Manage")]
    [ProducesResponseType(typeof(ApiResponse<ServiceCatalogItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateServiceCatalogItem(Guid catalogItemId, [FromBody] UpdateServiceCatalogItemDto request)
    {
        var result = await _organizationService.UpdateServiceCatalogItemAsync(catalogItemId, request);
        return Ok(ApiResponse<ServiceCatalogItemDto>.SuccessResult(result, "Service catalog item updated successfully."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Organizations.Delete")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteOrganization(Guid id)
    {
        await _organizationService.DeleteOrganizationAsync(id);
        return Ok(ApiResponse.SuccessResult("Organization deleted successfully."));
    }
}

