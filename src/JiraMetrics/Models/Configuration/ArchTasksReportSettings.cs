using JiraMetrics.Helpers;
using JiraMetrics.Models.ValueObjects;

namespace JiraMetrics.Models.Configuration;

/// <summary>
/// Represents validated architecture tasks report settings.
/// </summary>
public sealed record ArchTasksReportSettings
{

    /// <summary>
    /// Initializes a new instance of the <see cref="ArchTasksReportSettings"/> class.
    /// </summary>
    /// <param name="jql">Raw JQL or JQL template used to load architecture tasks.</param>
    public ArchTasksReportSettings(string jql)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jql);
        Jql = jql.Trim();
    }

    /// <summary>
    /// Gets raw JQL or JQL template used to load architecture tasks.
    /// </summary>
    public string Jql { get; }

    /// <summary>
    /// Builds final JQL for a specific reporting period.
    /// </summary>
    /// <param name="reportPeriod">Reporting period.</param>
    /// <returns>Resolved JQL string.</returns>
    public string BuildJql(ReportPeriod reportPeriod)
    {
        var resolved = $"(resolved >= \"{reportPeriod.Start:yyyy-MM-dd}\" AND resolved < \"{reportPeriod.EndExclusive:yyyy-MM-dd}\")";
        return ReplacePeriodTokens(reportPeriod, BuildCandidatesClause(reportPeriod), resolved);
    }

    internal ArchTasksReportSettings ForResolutionState(ReportPeriod period, ArchTaskResolutionState state)
    {
        // For each possible historical state the placeholders are constants. The enclosing JQL may use OR or NOT.
        var candidates = BuildCandidatesClause(period);
        const string noIssues = "(created IS EMPTY)";
        var openOrResolved = state == ArchTaskResolutionState.ResolvedBeforePeriod ? noIssues : candidates;
        var resolved = state == ArchTaskResolutionState.ResolvedDuringPeriod ? candidates : noIssues;
        return new ArchTasksReportSettings(ReplacePeriodTokens(period, openOrResolved, resolved));
    }

    private static string BuildCandidatesClause(ReportPeriod period) =>
        $"(created < \"{period.EndExclusive:yyyy-MM-dd}\" AND (resolved IS EMPTY OR resolved >= \"{period.Start:yyyy-MM-dd}\"))";

    private string ReplacePeriodTokens(ReportPeriod period, string openOrResolved, string resolved) =>
        Jql.Replace(LEGACY_MONTH_RESOLVED_CLAUSE_TOKEN_RU, MONTH_RESOLVED_CLAUSE_TOKEN, StringComparison.OrdinalIgnoreCase)
            .Replace(LEGACY_MONTH_RESOLVED_CLAUSE_TOKEN, MONTH_RESOLVED_CLAUSE_TOKEN, StringComparison.OrdinalIgnoreCase)
            .Replace(LEGACY_OPEN_OR_RESOLVED, openOrResolved, StringComparison.OrdinalIgnoreCase)
            .Replace(OPEN_OR_RESOLVED, openOrResolved, StringComparison.OrdinalIgnoreCase)
            .Replace(MONTH_RESOLVED_CLAUSE_TOKEN, resolved, StringComparison.OrdinalIgnoreCase)
            .Replace(MONTH_LABEL_TOKEN, period.Label.EscapeJqlString(), StringComparison.OrdinalIgnoreCase);

    private const string OPEN_OR_RESOLVED = "{{OpenOrResolvedInPeriod}}";
    private const string LEGACY_OPEN_OR_RESOLVED = "(resolved IS EMPTY OR {{MonthResolvedClause}})";
    private const string MONTH_LABEL_TOKEN = "{{MonthLabel}}";
    private const string MONTH_RESOLVED_CLAUSE_TOKEN = "{{MonthResolvedClause}}";
    private const string LEGACY_MONTH_RESOLVED_CLAUSE_TOKEN = "resolved in MonthLabel";
    private const string LEGACY_MONTH_RESOLVED_CLAUSE_TOKEN_RU = "resolved попадает в MonthLabel";
}
