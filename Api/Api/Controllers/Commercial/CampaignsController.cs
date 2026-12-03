using Api.Authorization;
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
public class CampaignsController : ControllerBase
{
    private readonly ICampaignService _campaignService;

    public CampaignsController(ICampaignService campaignService)
    {
        _campaignService = campaignService;
    }

    // Campaigns are created, changed and removed by the marketing head (or admin/director).
    private bool CanManageCampaigns =>
        User.IsInRole(nameof(UserRole.MarketingHead)) ||
        User.IsInRole(nameof(UserRole.Admin)) ||
        User.IsInRole(nameof(UserRole.Director));

    private ObjectResult Forbidden(string message) =>
        StatusCode(StatusCodes.Status403Forbidden,
            ApiResponse.Fail(message, statusCode: StatusCodes.Status403Forbidden));

    [HttpGet]
    [HasPermission("Commercial.View")]
    [ProducesResponseType(typeof(ApiResponse<List<CampaignDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCampaigns()
    {
        var result = await _campaignService.GetCampaignsAsync();
        return Ok(ApiResponse<List<CampaignDto>>.SuccessResult(result));
    }

    [HttpGet("{id:guid}")]
    [HasPermission("Commercial.View")]
    [ProducesResponseType(typeof(ApiResponse<CampaignDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCampaignById(Guid id)
    {
        var result = await _campaignService.GetCampaignByIdAsync(id);
        return Ok(ApiResponse<CampaignDto>.SuccessResult(result));
    }

    [HttpPost]
    [HasPermission("Commercial.Manage")]
    [ProducesResponseType(typeof(ApiResponse<CampaignDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateCampaign([FromBody] CreateCampaignDto request)
    {
        if (!CanManageCampaigns)
        {
            return Forbidden("Only the marketing head can launch new campaigns.");
        }

        var result = await _campaignService.CreateCampaignAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<CampaignDto>.SuccessResult(result, "Campaign created successfully.", StatusCodes.Status201Created));
    }

    [HttpPut("{id:guid}")]
    [HasPermission("Commercial.Manage")]
    [ProducesResponseType(typeof(ApiResponse<CampaignDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCampaign(Guid id, [FromBody] UpdateCampaignDto request)
    {
        // Budget, status and dates are the marketing head's decisions (M4).
        if (!CanManageCampaigns)
        {
            return Forbidden("Only the marketing head can change a campaign.");
        }

        var result = await _campaignService.UpdateCampaignAsync(id, request);
        return Ok(ApiResponse<CampaignDto>.SuccessResult(result, "Campaign updated successfully."));
    }

    [HttpDelete("{id:guid}")]
    [HasPermission("Commercial.Manage")]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteCampaign(Guid id)
    {
        if (!CanManageCampaigns)
        {
            return Forbidden("Only the marketing head can remove campaigns.");
        }

        await _campaignService.DeleteCampaignAsync(id);
        return Ok(ApiResponse.Ok("Campaign deleted successfully."));
    }
}
