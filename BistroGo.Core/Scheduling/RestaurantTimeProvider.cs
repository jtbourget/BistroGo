namespace BistroGo.Core.Scheduling;

/// <summary>
/// A <see cref="TimeProvider"/> whose local time zone matches the restaurant's configured zone
/// rather than the host operating system's time zone (which is typically UTC in cloud deployments).
/// </summary>
public sealed class RestaurantTimeProvider : TimeProvider
{
    private readonly TimeZoneInfo _timeZone;

    public RestaurantTimeProvider(TimeZoneInfo timeZone)
    {
        _timeZone = timeZone ?? throw new ArgumentNullException(nameof(timeZone));
    }

    public override TimeZoneInfo LocalTimeZone => _timeZone;

    /// <summary>
    /// Resolves <paramref name="timeZoneId"/> using system time zone data, falling back to
    /// <see cref="TimeZoneInfo.Local"/> if the ID is blank or unrecognized.
    /// </summary>
    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId) &&
            TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId.Trim(), out var tz))
        {
            return tz;
        }

        return TimeZoneInfo.Local;
    }

    /// <summary>
    /// Converts a stored timestamp (UTC, Unspecified assumed UTC from SQLite, or Local)
    /// into <paramref name="timeZone"/> (or <see cref="TimeZoneInfo.Local"/> when omitted).
    /// </summary>
    public static DateTime ConvertToZone(DateTime timestamp, TimeZoneInfo? timeZone = null)
    {
        var targetZone = timeZone ?? TimeZoneInfo.Local;
        if (timestamp.Kind == DateTimeKind.Local)
        {
            return TimeZoneInfo.ConvertTime(timestamp, targetZone);
        }

        var utc = DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, targetZone);
    }
}
