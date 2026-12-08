using JiraMetrics.Models;

namespace JiraMetrics.Abstractions.Presentation;

/// <summary>
/// Presents report-loading progress and successfully loaded report data.
/// </summary>
internal interface IJiraApplicationReportPresenter
{
    /// <summary>
    /// Displays the report period and enabled sections.
    /// </summary>
    void ShowLoadingStarted();

    /// <summary>
    /// Displays the loaded sections and their diagnostics.
    /// </summary>
    /// <param name="reportData">Loaded data for this report.</param>
    void ShowLoaded(JiraApplicationReportData reportData);
}
