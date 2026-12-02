/**
 * UserRole enum aligned directly with backend Infrustructure.Enums.UserRole:
 * User role values mirror Infrustructure.Enums.UserRole.
 */
export enum UserRole {
  Admin = 1,
  Director = 2,
  TeamLead = 3,
  SupportAgent = 4,
  ClientPortalUser = 5,
  MarketingLead = 6,
  SocialMedia = 7,
  Sales = 8,
  CustomerRelations = 9,
}

export const UserRoleNames: Record<UserRole, string> = {
  [UserRole.Admin]: 'Admin',
  [UserRole.Director]: 'Director',
  [UserRole.TeamLead]: 'TeamLead',
  [UserRole.SupportAgent]: 'SupportAgent',
  [UserRole.ClientPortalUser]: 'ClientPortalUser',
  [UserRole.MarketingLead]: 'MarketingLead',
  [UserRole.SocialMedia]: 'SocialMedia',
  [UserRole.Sales]: 'Sales',
  [UserRole.CustomerRelations]: 'CustomerRelations',
};

export const UserRoleLabels: Record<UserRole, string> = {
  [UserRole.Admin]: 'Administrator',
  [UserRole.Director]: 'Executive Director',
  [UserRole.TeamLead]: 'Team Lead',
  [UserRole.SupportAgent]: 'Support Agent',
  [UserRole.ClientPortalUser]: 'Client Representative',
  [UserRole.MarketingLead]: 'Marketing Team Lead',
  [UserRole.SocialMedia]: 'Social Media',
  [UserRole.Sales]: 'Sales',
  [UserRole.CustomerRelations]: 'Customer Relations',
};

export const USER_ROLE_OPTIONS = [
  { value: UserRole.SupportAgent, label: UserRoleLabels[UserRole.SupportAgent] },
  { value: UserRole.TeamLead, label: UserRoleLabels[UserRole.TeamLead] },
  { value: UserRole.Director, label: UserRoleLabels[UserRole.Director] },
  { value: UserRole.Admin, label: UserRoleLabels[UserRole.Admin] },
  { value: UserRole.ClientPortalUser, label: UserRoleLabels[UserRole.ClientPortalUser] },
  { value: UserRole.MarketingLead, label: UserRoleLabels[UserRole.MarketingLead] },
  { value: UserRole.SocialMedia, label: UserRoleLabels[UserRole.SocialMedia] },
  { value: UserRole.Sales, label: UserRoleLabels[UserRole.Sales] },
  { value: UserRole.CustomerRelations, label: UserRoleLabels[UserRole.CustomerRelations] },
];

/**
 * Normalizes any role representation (numeric integer enum or string name) to the UserRole enum.
 */
export function toUserRole(val: unknown): UserRole {
  if (typeof val === 'number' && val in UserRole) {
    return val as UserRole;
  }
  if (typeof val === 'string') {
    const num = Number(val);
    if (!isNaN(num) && num in UserRole) {
      return num as UserRole;
    }
    const clean = val.trim().toLowerCase();
    if (clean === 'admin') return UserRole.Admin;
    if (clean === 'director') return UserRole.Director;
    if (clean === 'teamlead' || clean === 'team lead') return UserRole.TeamLead;
    if (clean === 'supportagent' || clean === 'support agent') return UserRole.SupportAgent;
    if (clean === 'clientportaluser' || clean === 'client' || clean === 'client portal user') return UserRole.ClientPortalUser;
    if (clean === 'marketinglead' || clean === 'marketing lead' || clean === 'marketing team lead') return UserRole.MarketingLead;
    if (clean === 'socialmedia' || clean === 'social media') return UserRole.SocialMedia;
    if (clean === 'sales') return UserRole.Sales;
    if (clean === 'customerrelations' || clean === 'customer relations') return UserRole.CustomerRelations;
  }
  return UserRole.SupportAgent;
}

/**
 * Returns program name string (e.g. 'Admin', 'TeamLead', 'SupportAgent')
 */
export function getRoleName(val: unknown): string {
  const roleEnum = toUserRole(val);
  return UserRoleNames[roleEnum] || 'SupportAgent';
}

/**
 * Returns user-friendly display label (e.g. 'Administrator', 'Team Lead')
 */
export function getRoleLabel(val: unknown): string {
  const roleEnum = toUserRole(val);
  return UserRoleLabels[roleEnum] || 'Support Agent';
}

export interface UserProfile {
  id: string;
  userName: string;
  fullName: string;
  email: string;
  phoneNumber?: string;
  role: UserRole;
  isActive: boolean;
  createdAt: string;
  organizationId?: string;
  organizationName?: string;
  directPermissions?: string[];
  effectivePermissions?: string[];
}

export interface AuthTokenData {
  token: string;
  expiration: string;
}

export interface AuthUserData {
  id: string;
  fullName: string;
  email: string;
  role: UserRole | string;
  organizationId?: string;
  organizationName?: string;
}

export interface AuthResponse {
  success?: boolean;
  message?: string;
  tokenData?: AuthTokenData;
  user?: AuthUserData;
  token?: string;
  userId?: string;
  email?: string;
  fullName?: string;
  role?: UserRole | string;
  roles?: string[];
  permissions?: string[];
  organizationId?: string;
  organizationName?: string;
  expiresAt?: string;
}

export interface LoginRequest {
  usernameOrEmail: string;
  password?: string;
  encryptedPassword?: string;
}
