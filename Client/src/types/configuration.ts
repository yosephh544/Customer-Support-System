export interface SystemConfiguration {
  defaultDailyTouchpointTarget: number;
  maxDailyTouchpointTarget: number;
  touchpointStartHour: number;
  contractRenewalNoticeDays: number;
  renewalRemindersEnabled: boolean;
  notifyAdminsOnContractEvents: boolean;
  /** Time zone touchpoint slots are planned in, e.g. Africa/Addis_Ababa. */
  scheduleTimeZone?: string;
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
  scheduleTimeZone?: string;
}
