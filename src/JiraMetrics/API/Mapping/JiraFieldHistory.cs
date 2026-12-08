using JiraMetrics.Helpers;
using JiraMetrics.Models;
using JiraMetrics.Transport.Models;

namespace JiraMetrics.API.Mapping;

/// <summary>
/// Reads a Jira field's changes in chronological order through the observation time.
/// </summary>
internal static class JiraFieldHistory
{
    internal static IEnumerable<(DateTimeOffset At, JiraHistoryItemResponse Change)> Through(
        IReadOnlyList<JiraHistoryResponse> histories,
        string field,
        ReportWindow window) =>
        histories.Select(history => (At: history.Created.ParseNullableDateTimeOffset(), history.Id, history.Items))
            .Where(history => history.At is { } at && window.Observed(at))
            .OrderBy(static history => history.At)
            .ThenBy(static history => history.Id)
            .SelectMany(history => history.Items
                .Where(item => string.Equals(item.Field, field, StringComparison.OrdinalIgnoreCase))
                .Select(item => (history.At!.Value, item)));
}
