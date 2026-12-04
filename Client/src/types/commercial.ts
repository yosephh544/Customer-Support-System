export type CampaignType =
  | 'EmailBlast'
  | 'TradeEvent'
  | 'DirectFieldVisit'
  | 'Digital'
  | 'Referral';

export type CampaignStatus = 'Planning' | 'Active' | 'Completed' | 'Cancelled';

export type LeadSource =
  | 'Website'
  | 'Campaign'
  | 'DirectReferral'
  | 'FieldSales'
  | 'InboundInquiry';

export type LeadStage =
  | 'New'
  | 'Contacted'
  | 'DemoScheduled'
  | 'ProposalSent'
  | 'Negotiation'
  | 'Won'
  | 'Lost';

export interface Campaign {
  id: string;
  title: string;
  type: CampaignType;
  typeName: string;
  budgetETB: number;
  actualSpendETB: number;
  targetRegion: string;
  startDate: string;
  endDate: string;
  status: CampaignStatus;
  statusName: string;
  description?: string;
  leadCount: number;
  wonLeadCount: number;
  wonRevenueETB: number;
  roiPercentage: number;
  createdAt: string;
}

export interface CreateCampaignRequest {
  title: string;
  type: CampaignType;
  budgetETB: number;
  targetRegion: string;
  startDate: string;
  endDate: string;
  description?: string;
}

export interface UpdateCampaignRequest {
  title: string;
  type: CampaignType;
  budgetETB: number;
  actualSpendETB: number;
  targetRegion: string;
  startDate: string;
  endDate: string;
  status: CampaignStatus;
  description?: string;
}

export interface Lead {
  id: string;
  fullName: string;
  organizationName: string;
  email: string;
  phoneNumber: string;
  region: string;
  source: LeadSource;
  sourceName: string;
  stage: LeadStage;
  stageName: string;
  campaignId?: string;
  campaignTitle?: string;
  estimatedValueETB: number;
  interestedModules?: string;
  notes?: string;
  lostReason?: string;
  assignedSalesUserId?: string;
  assignedSalesUserName?: string;
  convertedOrganizationId?: string;
  convertedDate?: string;
  createdAt: string;
  /** Set when this is a new project for an organization that is already a customer. */
  existingOrganizationId?: string;
  isExistingCustomer?: boolean;
  /** A catalog project the prospect wants, if it is one we already deliver. */
  projectId?: string;
  projectName?: string;
}

export interface CreateLeadRequest {
  fullName: string;
  organizationName: string;
  email: string;
  phoneNumber: string;
  region?: string;
  source?: LeadSource;
  campaignId?: string;
  estimatedValueETB?: number;
  interestedModules?: string;
  notes?: string;
  assignedSalesUserId?: string;
  existingOrganizationId?: string;
  projectId?: string;
}

export interface UpdateLeadRequest {
  fullName: string;
  organizationName: string;
  email: string;
  phoneNumber: string;
  region?: string;
  source: LeadSource;
  stage: LeadStage;
  campaignId?: string;
  estimatedValueETB: number;
  interestedModules?: string;
  notes?: string;
  lostReason?: string;
  assignedSalesUserId?: string;
  existingOrganizationId?: string;
  projectId?: string;
}

export interface LeadFilterParams {
  stage?: string;
  source?: string;
  campaignId?: string;
  region?: string;
  assignedSalesUserId?: string;
  searchTerm?: string;
  pageNumber?: number;
  pageSize?: number;
}

export interface LeadPipelineSummary {
  totalLeads: number;
  totalPipelineValueETB: number;
  wonRevenueETB: number;
  winRatePercentage: number;
  stageCounts: Record<string, number>;
  stageValuesETB: Record<string, number>;
  sourceDistribution: Record<string, number>;
}

export interface ConvertLeadRequest {
  supportWindowMonths?: number;
  primarySupportSpecialistUserId?: string;
  serviceCatalogItemIds: string[];
  contractStartDate: string;
  contractEndDate: string;
  contractDocument: File;
  /** Deliver a project already in the catalog; leave empty to register a new project. */
  existingProjectId?: string;
  newProjectName?: string;
  /** Customer Relations officer who follows the customer after the sale. */
  relationshipManagerUserId?: string;
  customerAgreedToShowcase?: boolean;
}

export interface ConvertLeadResult {
  organizationId: string;
  organizationName: string;
  projectId: string;
  projectName: string;
  contactPersonId: string;
  contactPersonName: string;
  modulesProvisionedCount: number;
  isExistingCustomer?: boolean;
  clientAccountId?: string;
  message: string;
}

export type AccountHealth = 'NotAssessed' | 'Healthy' | 'NeedsAttention' | 'AtRisk';
export type PromotionStatus = 'NotRequested' | 'Requested' | 'InProgress' | 'Published' | 'Declined';

export interface ClientFollowUp {
  id: string;
  recordedByUserId: string;
  recordedByName?: string;
  channel: string;
  health: AccountHealth | number;
  healthName: AccountHealth;
  notes: string;
  nextFollowUpDate?: string;
  createdAt: string;
}

/** One customer using one project, followed by Customer Relations after the sale. */
export interface ClientAccount {
  id: string;
  organizationId: string;
  organizationName: string;
  projectId: string;
  projectName: string;
  relationshipManagerUserId?: string;
  relationshipManagerName?: string;
  health: AccountHealth | number;
  healthName: AccountHealth;
  lastFollowUpAt?: string;
  nextFollowUpDate?: string;
  isFollowUpDue: boolean;
  contractEndDate?: string;
  promotionStatus: PromotionStatus | number;
  promotionStatusName: PromotionStatus;
  createdAt: string;
  followUps: ClientFollowUp[];
}

export interface ClientAccountFilterParams {
  relationshipManagerUserId?: string;
  health?: AccountHealth;
  dueOnly?: boolean;
  unassignedOnly?: boolean;
  searchTerm?: string;
  pageNumber?: number;
  pageSize?: number;
}

export interface CreateClientFollowUpRequest {
  channel: string;
  health: AccountHealth;
  notes: string;
  nextFollowUpDate?: string;
}

export interface ReferNewProjectRequest {
  projectId?: string;
  notes: string;
  estimatedValueETB?: number;
}

/** A customer that agreed to be featured by Social Media. */
export interface ClientShowcase {
  accountId: string;
  organizationName: string;
  projectName: string;
  projectDescription?: string;
  promotionStatus: PromotionStatus | number;
  promotionStatusName: PromotionStatus;
  promotionNotes?: string;
  promotionUrl?: string;
  promotionUpdatedAt?: string;
}

export interface UpdateShowcaseRequest {
  status: 'InProgress' | 'Published' | 'Declined';
  notes?: string;
  url?: string;
}

export interface PublicLeadSubmissionRequest {
  fullName: string;
  organizationName: string;
  email: string;
  phoneNumber: string;
  region?: string;
  interestedModules?: string;
  notes?: string;
  campaignId?: string;
}

/** Someone a won deal can be handed to: Customer Relations or support staff. */
export interface HandoverStaff {
  id: string;
  fullName: string;
  role: number | string;
  roleName: 'CustomerRelations' | 'SupportAgent' | 'SupportHead' | string;
}
