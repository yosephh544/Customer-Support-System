import { api } from './client';
import type {
  Campaign,
  ClientAccount,
  ClientAccountFilterParams,
  ClientShowcase,
  CreateClientFollowUpRequest,
  ReferNewProjectRequest,
  UpdateShowcaseRequest,
  ConvertLeadRequest,
  ConvertLeadResult,
  CreateCampaignRequest,
  CreateLeadRequest,
  HandoverStaff,
  Lead,
  LeadFilterParams,
  LeadPipelineSummary,
  PagedResult,
  PublicLeadSubmissionRequest,
  UpdateCampaignRequest,
  UpdateLeadRequest,
} from '../types';

export const campaignsApi = {
  getCampaigns: () =>
    api.get<Campaign[]>('/campaigns'),

  getCampaignById: (id: string) =>
    api.get<Campaign>(`/campaigns/${id}`),

  createCampaign: (data: CreateCampaignRequest) =>
    api.post<Campaign>('/campaigns', data),

  updateCampaign: (id: string, data: UpdateCampaignRequest) =>
    api.put<Campaign>(`/campaigns/${id}`, data),

  deleteCampaign: (id: string) =>
    api.delete<void>(`/campaigns/${id}`),
};

export const leadsApi = {
  getLeads: (params?: LeadFilterParams) =>
    api.get<PagedResult<Lead>>('/leads', params),

  getPipelineSummary: () =>
    api.get<LeadPipelineSummary>('/leads/pipeline-summary'),

  getLeadById: (id: string) =>
    api.get<Lead>(`/leads/${id}`),

  createLead: (data: CreateLeadRequest) =>
    api.post<Lead>('/leads', data),

  updateLead: (id: string, data: UpdateLeadRequest) =>
    api.put<Lead>(`/leads/${id}`, data),

  getHandoverStaff: () =>
    api.get<HandoverStaff[]>('/leads/handover-staff'),

  convertToClient: (id: string, data: ConvertLeadRequest) => {
    const formData = new FormData();
    formData.append('SupportWindowMonths', String(data.supportWindowMonths ?? 12));
    formData.append('PrimarySupportSpecialistUserId', data.primarySupportSpecialistUserId || '');
    formData.append('ContractStartDate', data.contractStartDate);
    formData.append('ContractEndDate', data.contractEndDate);
    data.serviceCatalogItemIds.forEach((serviceId) => formData.append('ServiceCatalogItemIds', serviceId));
    formData.append('ContractDocument', data.contractDocument);
    if (data.existingProjectId) formData.append('ExistingProjectId', data.existingProjectId);
    if (data.newProjectName) formData.append('NewProjectName', data.newProjectName);
    if (data.relationshipManagerUserId) formData.append('RelationshipManagerUserId', data.relationshipManagerUserId);
    formData.append('CustomerAgreedToShowcase', String(!!data.customerAgreedToShowcase));
    return api.postForm<ConvertLeadResult>(`/leads/${id}/convert-to-client`, formData);
  },
};

/** Customers after the sale (Customer Relations) and their showcases (Social Media). */
export const clientAccountsApi = {
  getAccounts: (params?: ClientAccountFilterParams) =>
    api.get<PagedResult<ClientAccount>>('/client-accounts', params),

  getAccount: (id: string) =>
    api.get<ClientAccount>(`/client-accounts/${id}`),

  assignRelationshipManager: (id: string, relationshipManagerUserId: string | null) =>
    api.put<ClientAccount>(`/client-accounts/${id}/relationship-manager`, { relationshipManagerUserId }),

  addFollowUp: (id: string, data: CreateClientFollowUpRequest) =>
    api.post<ClientAccount>(`/client-accounts/${id}/follow-ups`, data),

  requestShowcase: (id: string) =>
    api.post<ClientAccount>(`/client-accounts/${id}/showcase-request`, {}),

  referNewProject: (id: string, data: ReferNewProjectRequest) =>
    api.post<Lead>(`/client-accounts/${id}/referrals`, data),

  getShowcases: () =>
    api.get<ClientShowcase[]>('/client-accounts/showcases'),

  updateShowcase: (id: string, data: UpdateShowcaseRequest) =>
    api.put<ClientShowcase>(`/client-accounts/showcases/${id}`, data),
};

export const publicApi = {
  submitLeadInquiry: (data: PublicLeadSubmissionRequest) =>
    api.post<Lead>('/public/leads', data),
};
