namespace JiraMetrics.Models;

/// <summary>
/// Calendar boundaries in the Jira user's time zone and the observation time for unfinished work.
/// </summary>
/// <param name="Start">First instant in the period.</param>
/// <param name="EndExclusive">First instant after the period.</param>
/// <param name="AsOf">Earlier of report generation and the end of the period.</param>
internal readonly record struct ReportWindow(DateTimeOffset Start, DateTimeOffset EndExclusive, DateTimeOffset AsOf)
{
    internal bool Includes(DateTimeOffset? at) => at >= Start && Observed(at);

    internal bool Observed(DateTimeOffset? at) => at < EndExclusive && at <= AsOf;
}
