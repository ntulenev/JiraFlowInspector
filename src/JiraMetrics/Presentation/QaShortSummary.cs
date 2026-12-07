using System.Globalization;

using JiraMetrics.Models;

namespace JiraMetrics.Presentation;

/// <summary>
/// Builds the ordered fields for the compact QA report from the loaded snapshots.
/// </summary>
internal static class QaShortSummary
{
    internal static IReadOnlyList<(string Label, string Value)> Build(JiraReportData data)
    {
        var tasks = data.Ratios.AllTasks;
        var bugs = data.IsOptionalSectionAvailable(OptionalReportSection.BugRatio)
            ? data.Ratios.Bugs : null;
        var qa = data.Settings.QaTransitionAnalysis.Enabled
            ? data.Transitions.QaTransitionAnalysis : null;
        var tests = data.Settings.TestCoverage is { Enabled: true }
            && data.IsOptionalSectionAvailable(OptionalReportSection.TestCoverage)
            ? data.Ratios.TestCoverage : null;

        var fields = new List<(string Label, string Value)>
        {
            ("Report Period", data.Settings.ReportPeriod.Label),
            ("Done Tasks (Period)", CountText(tasks?.MovedToDoneThisMonth.Value)),
            ("Rejected Tasks (Period)", CountText(tasks?.RejectedThisMonth.Value))
        };
        AddBugs(fields, "Open", bugs?.OpenIssues, productionFirst: true);
        AddBugs(fields, "Done", bugs?.DoneIssues, productionFirst: false);
        AddBugs(fields, "Rejected", bugs?.RejectedIssues, productionFirst: false);
        fields.AddRange([
            ("QA In Progress Tasks", CountText(qa?.PickupIssues.Count)),
            ("QA Coverage Total Tasks", CountText(qa?.AnalyzedIssueCount.Value)),
            ("QA On Hold Tasks", CountText(qa?.HoldIssues.Count)),
            ("QA On Hold p75 Days", DaysText(qa?.HoldDuration75)),
            ("Autotest-Covered Tasks", CountText(tests?.CoveredIssueCount.Value)),
            ("Autotest Coverage Total Tasks", CountText(tests?.TotalIssues.Value)),
            ("Total QA p75 Days", DaysText(qa?.TestingDuration75)),
            ("QA In Progress p75 Days", DaysText(qa?.PickupDuration75))
        ]);
        return fields;
    }

    private static void AddBugs(
        List<(string Label, string Value)> fields,
        string status,
        IReadOnlyList<IssueListItem>? issues,
        bool productionFirst)
    {
        fields.Add(($"{status} Bugs (All Envs)", CountText(issues?.Count)));
        var all = issues is null ? null : BugPriorityCounts.Count(issues);
        var production = issues is null ? null : BugPriorityCounts.Count(
            issues.Where(static issue => issue.ReporducedOnProd));
        var allFields = BugPriorityCounts.StandardPriorities.Select(priority =>
            ($"{status} Bugs {priority} (All Envs)",
                CountText(all?.GetValueOrDefault(priority))));
        var prodFields = BugPriorityCounts.StandardPriorities.Select(priority =>
            ($"{status} Production Bugs {priority}",
                CountText(production?.GetValueOrDefault(priority))));
        fields.AddRange(productionFirst ? prodFields : allFields);
        fields.AddRange(productionFirst ? allFields : prodFields);
    }

    private static string CountText(int? count) =>
        count?.ToString(CultureInfo.InvariantCulture) ?? UNAVAILABLE;

    private static string DaysText(TimeSpan? duration) =>
        duration?.TotalDays.ToString("0.##", CultureInfo.InvariantCulture) ?? UNAVAILABLE;

    internal const string TITLE = "QA Short Summary";
    private const string UNAVAILABLE = "N/A";
}
