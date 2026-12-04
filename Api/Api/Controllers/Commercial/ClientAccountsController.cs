using System.Security.Claims;
using Api.Authorization;
using Implementation.DTO.Commercial;
using Implementation.DTO.Common;
using Implementation.Interfaces.Commercial;
using Infrustructure.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Commercial;

/// <summary>
/// Customers after the sale. Customer Relations follows up on the accounts assigned to them;
/// the marketing head (and Admin/Director) see every account. Social Media works the showcase list.
/// </summary>
[ApiController]
[Route("api/client-accounts")]
[Authorize]
public class ClientAccountsController : ControllerBase
{
    private readonly IClientAccountService _accountService;

    public ClientAccountsController(IClientAccountService accountService)
    {
        _accountService = accountService;
    }

    private string CurrentUserId => User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;

    /// <summary>Customer Relations officers only see and work their own accounts.</summary>
    private string? RestrictToManagerId =>
        User.IsInRole(nameof(UserRole.CustomerRelations)) ? CurrentUserId : null;

    [HttpGet]
    [HasPermission("ClientAccounts.View")]
    public async Task<IActionResult> GetAccounts([FromQuery] ClientAccountFilterRequest filter)
    {
        var result = await _accountService.GetAccountsAsync(filter, RestrictToManagerId);
        return Ok(ApiResponse<PagedResult<ClientAccountDto>>.SuccessResult(result));
    }

    [HttpGet("{id:guid}")]
    [HasPermission("ClientAccounts.View")]
    public async Task<IActionResult> GetAccount(Guid id)
    {
        var result = await _accountService.GetAccountAsync(id, RestrictToManagerId);
        return Ok(ApiResponse<ClientAccountDto>.SuccessResult(result));
    }

    [HttpPut("{id:guid}/relationship-manager")]
    [HasPermission("ClientAccounts.Assign")]
    public async Task<IActionResult> AssignRelationshipManager(Guid id, [FromBody] AssignRelationshipManagerDto request)
    {
        var result = await _accountService.AssignRelationshipManagerAsync(id, request);
        return Ok(ApiResponse<ClientAccountDto>.SuccessResult(result, "Relationship manager updated."));
    }

    [HttpPost("{id:guid}/follow-ups")]
    [HasPermission("ClientAccounts.FollowUp")]
    public async Task<IActionResult> AddFollowUp(Guid id, [FromBody] CreateClientFollowUpDto request)
    {
        var result = await _accountService.AddFollowUpAsync(id, request, CurrentUserId, RestrictToManagerId);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<ClientAccountDto>.SuccessResult(result, "Follow-up recorded.", StatusCodes.Status201Created));
    }

    [HttpPost("{id:guid}/showcase-request")]
    [HasPermission("ClientAccounts.FollowUp")]
    public async Task<IActionResult> RequestShowcase(Guid id)
    {
        var result = await _accountService.RequestShowcaseAsync(id, RestrictToManagerId);
        return Ok(ApiResponse<ClientAccountDto>.SuccessResult(result, "Social Media has been asked to feature this customer."));
    }

    [HttpPost("{id:guid}/referrals")]
    [HasPermission("ClientAccounts.FollowUp")]
    public async Task<IActionResult> ReferNewProject(Guid id, [FromBody] ReferNewProjectDto request)
    {
        var result = await _accountService.ReferNewProjectAsync(id, request, CurrentUserId, RestrictToManagerId);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<LeadDto>.SuccessResult(result, "Referred to Sales as a new lead.", StatusCodes.Status201Created));
    }

    [HttpGet("showcases")]
    [HasPermission("Showcases.View")]
    public async Task<IActionResult> GetShowcases()
    {
        var result = await _accountService.GetShowcasesAsync();
        return Ok(ApiResponse<List<ClientShowcaseDto>>.SuccessResult(result));
    }

    [HttpPut("showcases/{id:guid}")]
    [HasPermission("Showcases.Manage")]
    public async Task<IActionResult> UpdateShowcase(Guid id, [FromBody] UpdateShowcaseDto request)
    {
        var result = await _accountService.UpdateShowcaseAsync(id, request);
        return Ok(ApiResponse<ClientShowcaseDto>.SuccessResult(result, "Showcase updated."));
    }
}
