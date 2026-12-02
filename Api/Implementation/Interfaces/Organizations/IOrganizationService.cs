using Implementation.DTO.Common;
using Implementation.DTO.Organizations;

namespace Implementation.Interfaces.Organizations;

public interface IOrganizationService
{
    Task<PagedResult<OrganizationSummaryDto>> GetOrganizationsAsync(OrganizationFilterRequest filter);
    Task<OrganizationDetailsDto> GetOrganizationByIdAsync(Guid id);
    Task<OrganizationDetailsDto> CreateOrganizationWithContractAsync(CreateOrganizationWithContractDto dto, ContractDocumentData document);
    Task<OrganizationDetailsDto> UpdateOrganizationAsync(Guid id, UpdateOrganizationDto dto);
    Task<OrganizationContractDto> RenewContractAsync(Guid organizationId, RenewOrganizationContractDto dto, ContractDocumentData document);
    Task<ContractDocumentDto> GetContractDocumentAsync(Guid organizationId, Guid contractId);
    Task<IReadOnlyList<ServiceCatalogItemDto>> GetServiceCatalogAsync(bool includeInactive = false);
    Task<ServiceCatalogItemDto> CreateServiceCatalogItemAsync(CreateServiceCatalogItemDto dto);
    Task<ServiceCatalogItemDto> UpdateServiceCatalogItemAsync(Guid id, UpdateServiceCatalogItemDto dto);
    Task ProcessContractLifecycleAsync();
    Task DeleteOrganizationAsync(Guid id);
}

