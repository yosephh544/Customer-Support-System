/**
 * UserRole enum aligned directly with backend Infrustructure.Enums.UserRole.
 * Numeric values are stable and must match the backend enum.
 */
export enum UserRole {
  Admin = 1,
  Director = 2,
  SupportHead = 3,
  SupportAgent = 4,
  Customer = 5,
  MarketingHead = 6,
  SocialMedia = 7,
  Sales = 8,
  CustomerRelations = 9,
}

export const UserRoleNames: Record<UserRole, string> = {
  [UserRole.Admin]: 'Admin',
  [UserRole.Director]: 'Director',
  [UserRole.SupportHead]: 'SupportHead',
  [UserRole.SupportAgent]: 'SupportAgent',
  [UserRole.Customer]: 'Customer',
  [UserRole.MarketingHead]: 'MarketingHead',
  [UserRole.SocialMedia]: 'SocialMedia',
  [UserRole.Sales]: 'Sales',
  [UserRole.CustomerRelations]: 'CustomerRelations',
};

export const UserRoleLabels: Record<UserRole, string> = {
  [UserRole.Admin]: 'System Administrator',
  [UserRole.Director]: 'Executive Director',
  [UserRole.SupportHead]: 'Support Head',
  [UserRole.SupportAgent]: 'Support Agent',
  [UserRole.Customer]: 'Customer',
  [UserRole.MarketingHead]: 'Marketing Head',
  [UserRole.SocialMedia]: 'Social Media',
  [UserRole.Sales]: 'Sales',
  [UserRole.CustomerRelations]: 'Customer Relations',
};

export type UserModule = 'support' | 'marketing' | 'customer' | 'administration';

export const USER_MODULE_OPTIONS: { value: UserModule; label: string }[] = [
  { value: 'support', label: 'Customer Support' },
  { value: 'marketing', label: 'Marketing' },
  { value: 'customer', label: 'Client Portal' },
  { value: 'administration', label: 'Administration' },
];

export const USER_MODULE_ROLES: Record<UserModule, UserRole[]> = {
  support: [UserRole.SupportHead, UserRole.SupportAgent],
  marketing: [
    UserRole.MarketingHead,
    UserRole.Sales,
    UserRole.SocialMedia,
    UserRole.CustomerRelations,
  ],
  customer: [UserRole.Customer],
  administration: [UserRole.Admin, UserRole.Director],
};

export function userModuleForRole(role: UserRole): UserModule {
  if (role === UserRole.Customer) return 'customer';
  if (role === UserRole.Admin || role === UserRole.Director) return 'administration';
  if (role === UserRole.SupportHead || role === UserRole.SupportAgent) return 'support';
  return 'marketing';
}

export const USER_ROLE_OPTIONS = [
  { value: UserRole.Admin, label: UserRoleLabels[UserRole.Admin] },
  { value: UserRole.Director, label: UserRoleLabels[UserRole.Director] },
  { value: UserRole.MarketingHead, label: UserRoleLabels[UserRole.MarketingHead] },
  { value: UserRole.Sales, label: UserRoleLabels[UserRole.Sales] },
  { value: UserRole.SocialMedia, label: UserRoleLabels[UserRole.SocialMedia] },
  { value: UserRole.CustomerRelations, label: UserRoleLabels[UserRole.CustomerRelations] },
  { value: UserRole.SupportHead, label: UserRoleLabels[UserRole.SupportHead] },
  { value: UserRole.SupportAgent, label: UserRoleLabels[UserRole.SupportAgent] },
  { value: UserRole.Customer, label: UserRoleLabels[UserRole.Customer] },
];

/**
 * Normalizes any role representation (numeric integer enum or string name) to the UserRole enum.
 * Legacy names are kept so existing sessions and stored values keep working after the rename.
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
    if (clean === 'admin' || clean === 'systemadmin' || clean === 'system admin') return UserRole.Admin;
    if (clean === 'director') return UserRole.Director;
    if (clean === 'supporthead' || clean === 'support head' || clean === 'teamlead' || clean === 'team lead') return UserRole.SupportHead;
    if (clean === 'supportagent' || clean === 'support agent') return UserRole.SupportAgent;
    if (clean === 'customer' || clean === 'client' || clean === 'clientportaluser' || clean === 'client portal user') return UserRole.Customer;
    if (clean === 'marketinghead' || clean === 'marketing head' || clean === 'marketinglead' || clean === 'marketing lead' || clean === 'marketing team lead') return UserRole.MarketingHead;
    if (clean === 'socialmedia' || clean === 'social media') return UserRole.SocialMedia;
    if (clean === 'sales') return UserRole.Sales;
    if (clean === 'customerrelations' || clean === 'customer relations') return UserRole.CustomerRelations;
  }
  return UserRole.SupportAgent;
}

/**
 * Returns program name string (e.g. 'Admin', 'SupportHead', 'Customer')
 */
export function getRoleName(val: unknown): string {
  const roleEnum = toUserRole(val);
  return UserRoleNames[roleEnum] || 'SupportAgent';
}

/**
 * Returns user-friendly display label (e.g. 'System Administrator', 'Support Head')
 */
export function getRoleLabel(val: unknown): string {
  const roleEnum = toUserRole(val);
  return UserRoleLabels[roleEnum] || 'Support Agent';
}

export const MARKETING_ROLES = [
  UserRole.MarketingHead,
  UserRole.Sales,
  UserRole.SocialMedia,
  UserRole.CustomerRelations,
] as const;

export function isMarketingRole(role: UserRole | null | undefined): boolean {
  return role !== null && role !== undefined && MARKETING_ROLES.includes(role as (typeof MARKETING_ROLES)[number]);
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
