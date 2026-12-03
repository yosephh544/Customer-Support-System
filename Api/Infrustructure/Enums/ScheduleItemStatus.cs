namespace Infrustructure.Enums;

public enum ScheduleItemStatus
{
    Pending = 0,
    Completed = 1,
    Skipped = 2,
    /// <summary>The slot passed without the touchpoint being done; a replacement is scheduled when a slot is free.</summary>
    Missed = 3
}

