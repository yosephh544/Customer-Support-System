export interface SystemConfiguration {
  defaultDailyTouchpointTarget: number;
  maxDailyTouchpointTarget: number;
  touchpointStartHour: number;
  contractRenewalNoticeDays: number;
  renewalRemindersEnabled: boolean;
  notifyAdminsOnContractEvents: boolean;
  updatedAt?: string;
  updatedBy?: string;
  updatedByName?: string;
}

export interface UpdateSystemConfigurationRequest {
  defaultDailyTouchpointTarget: number;
  maxDailyTouchpointTarget: number;
  touchpointStartHour: number;
  contractRenewalNoticeDays: number;
  renewalRemindersEnabled: boolean;
  notifyAdminsOnContractEvents: boolean;
}
