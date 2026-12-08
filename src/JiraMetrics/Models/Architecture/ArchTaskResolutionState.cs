namespace JiraMetrics.Models;

/// <summary>
/// Resolution state used to evaluate architecture query placeholders at the reporting boundary.
/// </summary>
internal enum ArchTaskResolutionState
{
    ResolvedBeforePeriod,
    Open,
    ResolvedDuringPeriod
}
