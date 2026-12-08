using System.Globalization;

namespace JiraMetrics.Helpers;

/// <summary>
/// DateTimeOffset helper extensions.
/// </summary>
public static class DateTimeOffsetHelpers
{
    /// <summary>
    /// Parses a nullable string into a nullable <see cref="DateTimeOffset"/>.
    /// </summary>
    /// <param name="value">Raw string value.</param>
    /// <returns>Parsed date-time value or <c>null</c>.</returns>
    public static DateTimeOffset? ParseNullableDateTimeOffset(this string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : null;
    }

    /// <summary>
    /// Finds the first valid instant of a date in the reporting time zone.
    /// </summary>
    /// <param name="date">Local calendar date.</param>
    /// <param name="timeZone">Time zone defining the calendar.</param>
    internal static DateTimeOffset StartOfDay(DateOnly date, TimeZoneInfo timeZone)
    {
        var local = date.ToDateTime(TimeOnly.MinValue);
        while (timeZone.IsInvalidTime(local))
        {
            local = local.AddMinutes(1);
        }

        var offset = timeZone.IsAmbiguousTime(local)
            ? timeZone.GetAmbiguousTimeOffsets(local).Max()
            : timeZone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }
}
