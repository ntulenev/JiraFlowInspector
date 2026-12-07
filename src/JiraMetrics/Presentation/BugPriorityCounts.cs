using JiraMetrics.Models;

namespace JiraMetrics.Presentation;

/// <summary>
/// Groups bugs by Jira priority for both the snapshot and the short summary.
/// </summary>
internal static class BugPriorityCounts
{
    internal static IReadOnlyList<string> StandardPriorities { get; } =
        ["P1", "P2", "P3", "P4"];

    internal static Dictionary<string, int> Count(IEnumerable<IssueListItem> issues) =>
        issues.Where(static issue => !string.IsNullOrWhiteSpace(issue.Priority))
            .CountBy(static issue => issue.Priority!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(StringComparer.OrdinalIgnoreCase);
}
