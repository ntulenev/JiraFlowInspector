using JiraMetrics.Helpers;
using JiraMetrics.Logic;
using JiraMetrics.Models;
using JiraMetrics.Models.Configuration;
using JiraMetrics.Models.ValueObjects;
using JiraMetrics.Transport.Models;

using Microsoft.Extensions.Options;

#pragma warning disable CS1591
namespace JiraMetrics.API.Mapping;

/// <summary>
/// Maps Jira issue responses into issue timelines.
/// </summary>
public sealed class IssueTimelineMapper : IIssueTimelineMapper
{
    /// <summary>
    /// Initializes a new instance of the <see cref="IssueTimelineMapper"/> class.
    /// </summary>
    /// <param name="transitionBuilder">Transition builder.</param>
    /// <param name="settings">Application settings.</param>
    /// <param name="runContext">Context shared by the current report run.</param>
    public IssueTimelineMapper(
        TransitionBuilder transitionBuilder,
        IOptions<AppSettings> settings,
        ReportRunContext runContext)
    {
        _transitionBuilder = transitionBuilder ?? throw new ArgumentNullException(nameof(transitionBuilder));
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(runContext);
        var resolved = settings.Value;
        _pullRequestFieldName = resolved.PullRequestFieldName ?? string.Empty;
        _runContext = runContext;
        _settings = resolved;
    }

    public IssueTimeline Map(JiraIssueResponse response, IssueKey fallbackKey)
    {
        ArgumentNullException.ThrowIfNull(response);

        if (response.Fields is null)
        {
            throw new JiraMappingException("Response missing fields.");
        }

        if (response.Fields.Created.ParseNullableDateTimeOffset() is not { } created)
        {
            throw new JiraMappingException("Issue created date is missing.");
        }

        var window = _runContext.GetWindow(_settings.ReportPeriod);
        var statusChanges = JiraFieldHistory.Through(response.Changelog?.Histories ?? [], "status", window)
            .Select(static item => (
                item.At,
                StatusName.FromNullable(item.Change.FromStatus),
                StatusName.FromNullable(item.Change.ToStatus)))
            .ToArray();
        var transitions = _transitionBuilder.BuildTransitions(statusChanges, created);
        var resolution = response.Fields.ResolutionDate.ParseNullableDateTimeOffset();
        var endTime = window.AsOf;
        if (resolution is { } at && window.Observed(at))
        {
            endTime = at;
        }
        else if (transitions.Count > 0)
        {
            var last = transitions[^1];
            if (string.Equals(last.To.Value, _settings.DoneStatusName.Value, StringComparison.OrdinalIgnoreCase)
                || string.Equals(last.To.Value, _settings.RejectStatusName?.Value, StringComparison.OrdinalIgnoreCase))
            {
                endTime = last.At;
            }
        }

        return IssueTimeline.Create(
            !string.IsNullOrWhiteSpace(response.Key) ? new IssueKey(response.Key.Trim()) : fallbackKey,
            IssueTypeName.FromNullable(response.Fields.IssueType?.Name),
            new IssueSummary(
                string.IsNullOrWhiteSpace(response.Fields.Summary)
                    ? "No summary"
                    : response.Fields.Summary),
            created,
            transitions,
            endTime,
            response.Fields.Subtasks.Count,
            HasPullRequest(response.Fields));
    }

    private bool HasPullRequest(JiraIssueFieldsResponse fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        if (fields.AdditionalFields is null || fields.AdditionalFields.Count == 0)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(_pullRequestFieldName)
            && fields.AdditionalFields.TryGetValue(_pullRequestFieldName, out var configuredPullRequestField)
            && PullRequestDetector.HasPullRequest(configuredPullRequestField))
        {
            return true;
        }

        foreach (var rawValue in fields.AdditionalFields.Values)
        {
            if (PullRequestDetector.HasPullRequest(rawValue))
            {
                return true;
            }
        }

        return false;
    }

    private readonly TransitionBuilder _transitionBuilder;
    private readonly string _pullRequestFieldName;
    private readonly ReportRunContext _runContext;
    private readonly AppSettings _settings;
}
#pragma warning restore CS1591

