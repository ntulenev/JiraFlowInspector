using System.Diagnostics;

using JiraMetrics.Models;
using JiraMetrics.Models.ValueObjects;

namespace JiraMetrics.Logic;

/// <summary>
/// Default application workflow implementation.
/// </summary>
public sealed class JiraApplication : IJiraApplication
{
    /// <summary>
    /// Initializes a new instance of the <see cref="JiraApplication"/> class.
    /// </summary>
    /// <param name="statusPresenter">Application status presenter.</param>
    /// <param name="requestTelemetryCollector">Jira transport telemetry collector.</param>
    /// <param name="reportLoader">Pre-analysis report data loader.</param>
    /// <param name="reportPresenter">Report-loading workflow presenter.</param>
    /// <param name="analysisRunner">Analysis and rendering workflow runner.</param>
    internal JiraApplication(
        IJiraStatusPresenter statusPresenter,
        IJiraRequestTelemetryCollector requestTelemetryCollector,
        IJiraApplicationReportLoader reportLoader,
        IJiraApplicationReportPresenter reportPresenter,
        IJiraApplicationAnalysisRunner analysisRunner)
    {
        ArgumentNullException.ThrowIfNull(statusPresenter);
        ArgumentNullException.ThrowIfNull(requestTelemetryCollector);
        ArgumentNullException.ThrowIfNull(reportLoader);
        ArgumentNullException.ThrowIfNull(reportPresenter);
        ArgumentNullException.ThrowIfNull(analysisRunner);

        _statusPresenter = statusPresenter;
        _requestTelemetryCollector = requestTelemetryCollector;
        _reportLoader = reportLoader;
        _reportPresenter = reportPresenter;
        _analysisRunner = analysisRunner;
    }

    /// <summary>
    /// Executes the application flow.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<JiraApplicationExitCode> RunAsync(CancellationToken cancellationToken = default)
    {
        _requestTelemetryCollector.Reset();
        var totalStopwatch = Stopwatch.StartNew();

        try
        {
            if (!await TryAuthenticateAsync(cancellationToken).ConfigureAwait(false))
            {
                return JiraApplicationExitCode.ReportLoadFailed;
            }

            _reportPresenter.ShowLoadingStarted();
            var loadResult = await _reportLoader.LoadAsync(cancellationToken).ConfigureAwait(false);
            if (loadResult is ReportLoadResult.Failure failure)
            {
                _statusPresenter.ShowIssueSearchFailed(failure.Error);
                return JiraApplicationExitCode.ReportLoadFailed;
            }

            var success = (ReportLoadResult.Success)loadResult;
            _reportPresenter.ShowLoaded(success.ReportData);
            var reportGenerationOutcome = await _analysisRunner
                .RunAsync(success.ReportData, cancellationToken)
                .ConfigureAwait(false);
            return reportGenerationOutcome == ReportGenerationOutcome.Succeeded
                ? JiraApplicationExitCode.Success
                : JiraApplicationExitCode.ReportGenerationFailed;
        }
        finally
        {
            totalStopwatch.Stop();
            _statusPresenter.ShowSpacer();
            _statusPresenter.ShowExecutionSummary(
                totalStopwatch.Elapsed,
                _requestTelemetryCollector.GetSummary());
        }
    }

    private async Task<bool> TryAuthenticateAsync(CancellationToken cancellationToken)
    {
        _statusPresenter.ShowAuthenticationStarted();

        try
        {
            var user = await _reportLoader.GetReportUserAsync(cancellationToken).ConfigureAwait(false);
            _statusPresenter.ShowAuthenticationSucceeded(user);
            return true;
        }
        catch (Exception ex) when (ReportLoadExceptionClassifier.IsExpected(ex))
        {
            _statusPresenter.ShowAuthenticationFailed(ErrorMessage.FromException(ex));
            return false;
        }
        catch (Exception ex)
        {
            _statusPresenter.ShowAuthenticationFailed(ErrorMessage.FromException(ex));
            throw;
        }
    }

    private readonly IJiraStatusPresenter _statusPresenter;
    private readonly IJiraRequestTelemetryCollector _requestTelemetryCollector;
    private readonly IJiraApplicationReportLoader _reportLoader;
    private readonly IJiraApplicationReportPresenter _reportPresenter;
    private readonly IJiraApplicationAnalysisRunner _analysisRunner;
}

