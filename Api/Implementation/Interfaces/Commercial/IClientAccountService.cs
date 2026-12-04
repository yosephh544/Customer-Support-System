using Implementation.DTO.Commercial;
using Implementation.DTO.Common;

namespace Implementation.Interfaces.Commercial;

public interface IClientAccountService
{
    /// <summary>restrictToManagerId: when set, only that Customer Relations officer's accounts are visible.</summary>
    Task<PagedResult<ClientAccountDto>> GetAccountsAsync(ClientAccountFilterRequest filter, string? restrictToManagerId);
    Task<ClientAccountDto> GetAccountAsync(Guid id, string? restrictToManagerId);
    Task<ClientAccountDto> AssignRelationshipManagerAsync(Guid id, AssignRelationshipManagerDto request);
    Task<ClientAccountDto> AddFollowUpAsync(Guid id, CreateClientFollowUpDto request, string currentUserId, string? restrictToManagerId);
    Task<ClientAccountDto> RequestShowcaseAsync(Guid id, string? restrictToManagerId);
    Task<LeadDto> ReferNewProjectAsync(Guid id, ReferNewProjectDto request, string currentUserId, string? restrictToManagerId);
    Task<List<ClientShowcaseDto>> GetShowcasesAsync();
    Task<ClientShowcaseDto> UpdateShowcaseAsync(Guid id, UpdateShowcaseDto request);
}
