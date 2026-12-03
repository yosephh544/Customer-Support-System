using System.ComponentModel.DataAnnotations;

namespace Implementation.DTO.Configuration;

public class SystemConfigurationDto
{
    public int DefaultDailyTouchpointTarget { get; set; } = 1;

    public int MaxDailyTouchpointTarget { get; set; } = 10;

    public int TouchpointStartHour { get; set; } = 9;

    public int ContractRenewalNoticeDays { get; set; } = 30;

    public bool RenewalRemindersEnabled { get; set; } = true;

    public bool NotifyAdminsOnContractEvents { get; set; } = false;

    /// <summary>Time zone that touchpoint slots are planned in, e.g. Africa/Addis_Ababa.</summary>
    public string ScheduleTimeZone { get; set; } = "Africa/Addis_Ababa";

    public DateTime? UpdatedAt { get; set; }

    public string? UpdatedBy { get; set; }

    public string? UpdatedByName { get; set; }
}

public class UpdateSystemConfigurationDto
{
    [Range(1, 10)]
    public int DefaultDailyTouchpointTarget { get; set; } = 1;

    [Range(1, 10)]
    public int MaxDailyTouchpointTarget { get; set; } = 10;

    [Range(0, 23)]
    public int TouchpointStartHour { get; set; } = 9;

    [Range(0, 3650)]
    public int ContractRenewalNoticeDays { get; set; } = 30;

    public bool RenewalRemindersEnabled { get; set; } = true;

    public bool NotifyAdminsOnContractEvents { get; set; } = false;

    /// <summary>Optional. Left out, the current time zone is kept.</summary>
    [MaxLength(100)]
    public string? ScheduleTimeZone { get; set; }
}
