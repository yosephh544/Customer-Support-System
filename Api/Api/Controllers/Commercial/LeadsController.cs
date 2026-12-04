using System.Security.Claims;
using Api.Authorization;
using Api.Helpers;
using Implementation.DTO.Commercial;
using Implementation.DTO.Common;
using Implementation.Interfaces.Commercial;
using Infrustructure.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Commercial;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LeadsController : ControllerBase
{
    private readonly ILeadService _leadService;

    public LeadsController(ILeadService leadService)
    {
        _leadService = leadService;
    }

    private string? CurrentUserId => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    // Sales and Customer Relations work only the leads assigned to them.
    private bool RestrictedToOwnLeads =>
        User.IsInRole(nameof(UserRole.Sales)) || User.IsInRole(nameof(UserRole.CustomerRelations));

    // Social Media sees marketing-channel leads only, without deal value, owner or notes (M5).
    private bool RestrictedToMarketingLeads => User.IsInRole(nameof(UserRole.SocialMedia));

    private static readonly LeadSource[] MarketingSources =
    {
        LeadSource.Website,
        LeadSource.Campaign,
        LeadSource.InboundInquiry
    };

    private static LeadDto RedactForMarketing(LeadDto lead)
    {
        lead.EstimatedValueETB = 0m;
        lead.AssignedSalesUserId = null;
        lead.AssignedSalesUserName = null;
        lead.Notes = null;
        lead.LostReason = null;
        return lead;
    }

    // Heads (and admins/directors) own the pipeline: creating, assigning, and full edits.
    private bool CanManagePipeline =>
        User.IsInRole(nameof(UserRole.MarketingHead)) ||
        User.IsInRole(nameof(UserRole.Admin)) ||
        User.IsInRole(nameof(UserRole.Director));

    private ObjectResult Forbidden(string message) =>
        StatusCode(StatusCodes.Status403Forbidden,
            ApiResponse.Fail(message, statusCode: StatusCodes.Status403Forbidden));

    [HttpGet]
    [HasPermission("Commercial.View")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<LeadDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLeads([FromQuery] LeadFilterRequest filter)
    {
        if (RestrictedToOwnLeads)
        {
            filter.AssignedSalesUserId = CurrentUserId;
        }

        if (RestrictedToMarketingLeads)
        {
            filter.MarketingSourcesOnly = true;
        }

        var result = await _leadService.GetLeadsAsync(filter);
        if (RestrictedToMarketingLeads)
        {
            foreach (var lead in result.Items)
            {
                RedactForMarketing(lead);
            }
        }

        return Ok(ApiResponse<PagedResult<LeadDto>>.SuccessResult(result));
    }

    [HttpGet("pipeline-summary")]
    [HasPermission("Commercial.View")]
    [ProducesResponseType(typeof(ApiResponse<LeadPipelineSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPipelineSummary()
    {
        var result = await _leadService.GetPipelineSummaryAsync(RestrictedToOwnLeads ? CurrentUserId : null);
        if (RestrictedToMarketingLeads)
        {
            // Social Media gets counts and channel mix, not deal values.
            result.TotalPipelineValueETB = 0m;
            result.WonRevenueETB = 0m;
            result.StageValuesETB = new Dictionary<string, decimal>();
        }
        return Ok(ApiResponse<LeadPipelineSummaryDto>.SuccessResult(result));
    }

    [HttpGet("{id:guid}")]
    [HasPermission("Commercial.View")]
    [ProducesResponseType(typeof(ApiResponse<LeadDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLeadById(Guid id)
    {
        var result = await _leadService.GetLeadByIdAsync(id);

        if (RestrictedToOwnLeads &&
            !string.Equals(result.AssignedSalesUserId, CurrentUserId, StringComparison.OrdinalIgnoreCase))
        {
            return Forbidden("You can only view leads assigned to you.");
        }

        if (RestrictedToMarketingLeads)
        {
            if (!MarketingSources.Contains(result.Source))
            {
                return Forbidden("You can only view leads from marketing channels.");
            }
            RedactForMarketing(result);
        }

        return Ok(ApiResponse<LeadDto>.SuccessResult(result));
    }

    [HttpPost]
    [HasPermission("Commercial.Manage")]
    [ProducesResponseType(typeof(ApiResponse<LeadDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateLead([FromBody] CreateLeadDto request)
    {
        if (!CanManagePipeline)
        {
            // Sales registers its own opportunities: new organizations, or new projects for existing ones.
            if (!User.IsInRole(nameof(UserRole.Sales)))
            {
                return Forbidden("Only Sales and the marketing head can register new opportunities.");
            }

            request.AssignedSalesUserId = CurrentUserId;
        }

        var result = await _leadService.CreateLeadAsync(request, CurrentUserId);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<LeadDto>.SuccessResult(result, "Lead registered successfully.", StatusCodes.Status201Created));
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Commercial.Manage")]
    [ProducesResponseType(typeof(ApiResponse<LeadDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateLead(Guid id, [FromBody] UpdateLeadDto request)
    {
        if (!CanManagePipeline)
        {
            if (!RestrictedToOwnLeads)
            {
                return Forbidden("You do not have permission to update commercial leads.");
            }

            var existing = await _leadService.GetLeadByIdAsync(id);
            if (!string.Equals(existing.AssignedSalesUserId, CurrentUserId, StringComparison.OrdinalIgnoreCase))
            {
                return Forbidden("You can only update leads assigned to you.");
            }

            // Assignment changes remain a head responsibility.
            request.AssignedSalesUserId = existing.AssignedSalesUserId;
        }

        var result = await _leadService.UpdateLeadAsync(id, request, CurrentUserId);
        return Ok(ApiResponse<LeadDto>.SuccessResult(result, "Lead details updated successfully."));
    }

    /// <summary>Customer Relations officers and support staff to pick from when converting a won deal.</summary>
    [HttpGet("handover-staff")]
    [HasPermission("Commercial.Convert")]
    public async Task<IActionResult> GetHandoverStaff()
    {
        var result = await _leadService.GetHandoverStaffAsync();
        return Ok(ApiResponse<List<HandoverStaffDto>>.SuccessResult(result));
    }

    [HttpPost("{id:guid}/convert-to-client")]
    [HasPermission("Commercial.Convert")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [ProducesResponseType(typeof(ApiResponse<ConvertLeadResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConvertLeadToClient(
        Guid id,
        [FromForm] ConvertLeadDto request,
        [FromForm] IFormFile? contractDocument)
    {
        if (RestrictedToOwnLeads)
        {
            var existing = await _leadService.GetLeadByIdAsync(id);
            if (!string.Equals(existing.AssignedSalesUserId, CurrentUserId, StringComparison.OrdinalIgnoreCase))
            {
                return Forbidden("You can only convert leads assigned to you.");
            }
        }

        var document = await ContractDocumentReader.ReadAsync(contractDocument);
        var result = await _leadService.ConvertLeadToClientAsync(id, request, document, CurrentUserId);
        return Ok(ApiResponse<ConvertLeadResultDto>.SuccessResult(result, "Lead converted into active Customer Organization & Project successfully."));
    }
}
