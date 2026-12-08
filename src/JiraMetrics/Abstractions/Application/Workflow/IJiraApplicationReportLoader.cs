using JiraMetrics.Models;

namespace JiraMetrics.Abstractions.Application.Workflow;

/// <summary>
/// Loads report data required before detailed issue analysis starts.
/// </summary>
internal interface IJiraApplicationReportLoader
{
    /// <summary>
    /// Gets the authenticated user and reporting time zone.
    /// </summary>
    /// <param name="cancellationToken">Token that cancels Jira requests.</param>
    Task<JiraAuthUser> GetReportUserAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Loads the required and optional report data.
    /// </summary>
    /// <param name="cancellationToken">Token that cancels Jira requests.</param>
    Task<ReportLoadResult> LoadAsync(CancellationToken cancellationToken);
}
