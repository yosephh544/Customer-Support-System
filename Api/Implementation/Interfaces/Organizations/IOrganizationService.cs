using Implementation.DTO.Common;
using Implementation.DTO.Organizations;

namespace Implementation.Interfaces.Organizations;

public interface IOrganizationService
{
    Task<PagedResult<OrganizationSummaryDto>> GetOrganizationsAsync(OrganizationFilterRequest filter);
    Task<OrganizationDetailsDto> GetOrganizationByIdAsync(Guid id);
    Task<OrganizationDetailsDto> CreateOrganizationWithContractAsync(
        CreateOrganizationDto dto,
        IReadOnlyList<ProjectContractRequest> contracts);
    Task<OrganizationDetailsDto> UpdateOrganizationAsync(Guid id, UpdateOrganizationDto dto);
    Task<OrganizationDetailsDto> AddOrganizationProjectAsync(
        Guid organizationId,
        Guid projectId,
        RenewOrganizationContractDto dto,
        ContractDocumentData document);
    Task RemoveOrganizationProjectAsync(Guid organizationId, Guid projectId);
    Task<OrganizationContractDto> RenewContractAsync(
        Guid organizationId,
        Guid projectId,
        RenewOrganizationContractDto dto,
        ContractDocumentData document);
    Task<ContractDocumentDto> GetContractDocumentAsync(Guid organizationId, Guid contractId);
    Task<IReadOnlyList<ServiceCatalogItemDto>> GetServiceCatalogAsync(bool includeInactive = false);
    Task<ServiceCatalogItemDto> CreateServiceCatalogItemAsync(CreateServiceCatalogItemDto dto);
    Task<ServiceCatalogItemDto> UpdateServiceCatalogItemAsync(Guid id, UpdateServiceCatalogItemDto dto);
    Task ProcessContractLifecycleAsync();
    Task DeleteOrganizationAsync(Guid id);
}
