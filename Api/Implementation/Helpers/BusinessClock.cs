namespace Implementation.Helpers;

/// <summary>
/// Touchpoint slots are stored as local wall-clock times (09:00 means 09:00 where the team works),
/// which is also how the web app shows them. Anything that compares a slot with "now" must use
/// the business time zone, not UTC.
/// </summary>
public static class BusinessClock
{
    public const string DefaultTimeZoneId = "Africa/Addis_Ababa";

    public static bool TryResolve(string? timeZoneId, out TimeZoneInfo timeZone)
    {
        timeZone = TimeZoneInfo.Utc;
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return false;

        var id = timeZoneId.Trim();
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(id);
            return true;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
        }

        // Accept either naming scheme on any server (IANA "Africa/Addis_Ababa" or Windows "E. Africa Standard Time").
        if ((TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var converted) ||
             TimeZoneInfo.TryConvertWindowsIdToIanaId(id, out converted)) && converted != null)
        {
            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(converted);
                return true;
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
            }
        }

        return false;
    }

    public static TimeZoneInfo Resolve(string? timeZoneId)
    {
        if (TryResolve(timeZoneId, out var timeZone))
            return timeZone;
        return TryResolve(DefaultTimeZoneId, out timeZone) ? timeZone : TimeZoneInfo.Utc;
    }

    /// <summary>The current local time in the business time zone (DateTimeKind.Unspecified, like stored slots).</summary>
    public static DateTime Now(TimeZoneInfo timeZone) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone), DateTimeKind.Unspecified);
}
