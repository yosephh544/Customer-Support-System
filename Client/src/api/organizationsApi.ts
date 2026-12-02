import { api, downloadFile } from './client';
import type { Organization, PagedResult, PaginationParams } from '../types';
import type { ServiceCatalogItem } from '../types/organization';

export interface CreateOrganizationInput {
  name: string;
  email?: string;
  phone?: string;
  address?: string;
  isActive?: boolean;
}

export interface UpdateOrganizationInput {
  name: string;
  email?: string;
  phone?: string;
  address?: string;
  isActive: boolean;
  serviceCatalogItemIds?: string[];
}

export interface ProjectContractInput {
  projectId: string;
  startDate: string;
  endDate: string;
  document: File;
}

export interface CreateOrganizationWithContractInput extends CreateOrganizationInput {
  contracts: ProjectContractInput[];
  serviceCatalogItemIds?: string[];
}

export interface AddOrganizationProjectInput {
  projectId: string;
  contractStartDate: string;
  contractEndDate: string;
  contractDocument: File;
}

export interface RenewOrganizationContractInput {
  contractStartDate: string;
  contractEndDate: string;
  contractDocument: File;
}

export interface ServiceCatalogItemInput {
  name: string;
  description?: string;
  isActive?: boolean;
}

export const organizationsApi = {
  getOrganizations: (params?: PaginationParams & { isActive?: boolean }) =>
    api.get<PagedResult<Organization>>('/organizations', params),

  getOrganizationById: (id: string) =>
    api.get<Organization>(`/organizations/${id}`),

  createOrganizationWithContract: (data: CreateOrganizationWithContractInput) => {
    const formData = new FormData();
    formData.append('Name', data.name);
    formData.append('Email', data.email || '');
    formData.append('Phone', data.phone || '');
    formData.append('Address', data.address || '');
    formData.append('IsActive', String(data.isActive ?? true));
    data.contracts.forEach((contract, index) => {
      formData.append(`Contracts[${index}].ProjectId`, contract.projectId);
      formData.append(`Contracts[${index}].StartDate`, contract.startDate);
      formData.append(`Contracts[${index}].EndDate`, contract.endDate);
      formData.append(`Contracts[${index}].Document`, contract.document);
    });
    (data.serviceCatalogItemIds || []).forEach((id) => formData.append('ServiceCatalogItemIds', id));
    return api.postForm<Organization>('/organizations/with-contract', formData);
  },

  updateOrganization: (id: string, data: UpdateOrganizationInput) =>
    api.put<Organization>(`/organizations/${id}`, data),

  addOrganizationProject: (id: string, data: AddOrganizationProjectInput) => {
    const formData = new FormData();
    formData.append('ProjectId', data.projectId);
    formData.append('ContractStartDate', data.contractStartDate);
    formData.append('ContractEndDate', data.contractEndDate);
    formData.append('ContractDocument', data.contractDocument);
    return api.postForm<Organization>(`/organizations/${id}/projects`, formData);
  },

  removeOrganizationProject: (id: string, projectId: string) =>
    api.delete<void>(`/organizations/${id}/projects/${projectId}`),

  renewContract: (id: string, projectId: string, data: RenewOrganizationContractInput) => {
    const formData = new FormData();
    formData.append('ContractStartDate', data.contractStartDate);
    formData.append('ContractEndDate', data.contractEndDate);
    formData.append('ContractDocument', data.contractDocument);
    return api.postForm<{ id: string; projectId: string; startDate: string; endDate: string; documentFileName: string; status: string }>(
      `/organizations/${id}/projects/${projectId}/contracts`,
      formData
    );
  },

  getContractDocument: (organizationId: string, contractId: string) =>
    downloadFile(`/organizations/${organizationId}/contracts/${contractId}/document`),

  getServiceCatalog: (includeInactive = false) =>
    api.get<ServiceCatalogItem[]>('/organizations/service-catalog', { includeInactive }),

  createServiceCatalogItem: (data: ServiceCatalogItemInput) =>
    api.post<ServiceCatalogItem>('/organizations/service-catalog', data),

  updateServiceCatalogItem: (id: string, data: ServiceCatalogItemInput & { isActive: boolean }) =>
    api.put<ServiceCatalogItem>(`/organizations/service-catalog/${id}`, data),

  deleteOrganization: (id: string) =>
    api.delete<void>(`/organizations/${id}`),
};

