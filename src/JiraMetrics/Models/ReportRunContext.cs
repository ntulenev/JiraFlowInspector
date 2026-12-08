using JiraMetrics.Models.ValueObjects;

namespace JiraMetrics.Models;

/// <summary>
/// Time context shared by every stage of a single report run.
/// </summary>
public sealed record ReportRunContext
{
    /// <summary>
    /// Initializes a new report run context.
    /// </summary>
    /// <param name="generatedAt">Timestamp captured once for the report run.</param>
    public ReportRunContext(DateTimeOffset generatedAt)
    {
        GeneratedAt = generatedAt;
    }

    /// <summary>
    /// Gets the timestamp captured for the report run.
    /// </summary>
    public DateTimeOffset GeneratedAt { get; }

    internal TimeZoneInfo JiraTimeZone { get; set; } = TimeZoneInfo.Utc;

    internal ReportWindow GetWindow(ReportPeriod period)
    {
        var start = TimeZoneInfo.ConvertTimeToUtc(period.Start.ToDateTime(TimeOnly.MinValue), JiraTimeZone);
        var end = TimeZoneInfo.ConvertTimeToUtc(period.EndExclusive.ToDateTime(TimeOnly.MinValue), JiraTimeZone);
        return new ReportWindow(start, end, GeneratedAt < end ? GeneratedAt : end);
    }

    /// <summary>
    /// Creates a context using the supplied time provider.
    /// </summary>
    /// <param name="timeProvider">Source of the current time.</param>
    /// <returns>A new report run context.</returns>
    public static ReportRunContext Create(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return new ReportRunContext(timeProvider.GetLocalNow());
    }
}
