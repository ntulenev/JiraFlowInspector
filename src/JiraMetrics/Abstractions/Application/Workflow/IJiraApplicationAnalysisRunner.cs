using JiraMetrics.Models;

namespace JiraMetrics.Abstractions.Application.Workflow;

/// <summary>
/// Runs timeline loading, analysis, presentation, and rendering for prepared report data.
/// </summary>
internal interface IJiraApplicationAnalysisRunner
{
    /// <summary>
    /// Analyzes the selected issues and renders the report.
    /// </summary>
    /// <param name="reportData">Loaded data for this report.</param>
    /// <param name="cancellationToken">Token that cancels Jira requests.</param>
    Task<ReportGenerationOutcome> RunAsync(
        JiraApplicationReportData reportData,
        CancellationToken cancellationToken);
}
