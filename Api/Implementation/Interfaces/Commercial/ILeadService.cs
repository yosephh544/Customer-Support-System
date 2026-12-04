using Implementation.DTO.Commercial;
using Implementation.DTO.Common;
using Implementation.DTO.Organizations;

namespace Implementation.Interfaces.Commercial;

public interface ILeadService
{
    Task<PagedResult<LeadDto>> GetLeadsAsync(LeadFilterRequest filter);
    Task<LeadDto> GetLeadByIdAsync(Guid id);
    Task<LeadDto> CreateLeadAsync(CreateLeadDto request, string? currentUserId);
    Task<LeadDto> UpdateLeadAsync(Guid id, UpdateLeadDto request, string? currentUserId);
    Task<LeadDto> SubmitPublicLeadAsync(PublicLeadSubmissionDto request);
    Task<ConvertLeadResultDto> ConvertLeadToClientAsync(
        Guid leadId,
        ConvertLeadDto request,
        ContractDocumentData contractDocument,
        string? currentUserId);
    Task<LeadPipelineSummaryDto> GetPipelineSummaryAsync(string? assignedSalesUserId = null);

    /// <summary>Active Customer Relations and support staff a won deal can be handed to (names only).</summary>
    Task<List<HandoverStaffDto>> GetHandoverStaffAsync();
}
