using JiraMetrics.API.Mapping;
using JiraMetrics.Helpers;
using JiraMetrics.Models;
using JiraMetrics.Models.Configuration;
using JiraMetrics.Models.ValueObjects;
using JiraMetrics.Transport.Models;

using Microsoft.Extensions.Options;

namespace JiraMetrics.API;

/// <summary>
/// Executes issue-list searches and maps their results into application models.
/// </summary>
internal sealed class JiraIssueSearchClient : IJiraIssueSearchClient
{

    public JiraIssueSearchClient(
        IJiraSearchExecutor searchExecutor,
        IJiraJqlFacade jqlFacade,
        IJiraFieldResolver fieldResolver,
        IOptions<AppSettings> settings,
        ReportRunContext runContext)
    {
        ArgumentNullException.ThrowIfNull(searchExecutor);
        ArgumentNullException.ThrowIfNull(jqlFacade);
        ArgumentNullException.ThrowIfNull(fieldResolver);

        _searchExecutor = searchExecutor;
        _jqlFacade = jqlFacade;
        _fieldResolver = fieldResolver;
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings.Value;
        _runContext = runContext ?? throw new ArgumentNullException(nameof(runContext));
    }

    public async Task<IReadOnlyList<IssueKey>> GetIssueKeysMovedToDoneThisMonthAsync(
        ProjectKey projectKey,
        StatusName doneStatusName,
        CreatedAfterDate? createdAfter,
        CancellationToken cancellationToken)
    {
        var jql = _jqlFacade.BuildMovedToDoneIssueKeysQuery(projectKey, doneStatusName, createdAfter);
        var issues = await _searchExecutor
            .SearchIssuesAsync(jql, JiraSearchFields.From("key", "updated", "status"), cancellationToken)
            .ConfigureAwait(false);
        var finished = await MapPeriodIssuesAsync(issues, doneStatusName, null, false, cancellationToken).ConfigureAwait(false);
        return [.. finished.Select(static issue => issue.Key)];
    }

    public async Task<IReadOnlyList<IssueListItem>> GetIssuesCreatedThisMonthAsync(
        ProjectKey projectKey,
        IReadOnlyList<IssueTypeName> issueTypes,
        CancellationToken cancellationToken,
        JiraFieldName? reporducedOnProdFieldName = null)
    {
        var jql = _jqlFacade.BuildCreatedIssuesQuery(projectKey, issueTypes);
        var context = await CreateIssueListMappingContextAsync(reporducedOnProdFieldName, cancellationToken)
            .ConfigureAwait(false);
        var issues = await _searchExecutor
            .SearchIssuesAsync(
                jql,
                BuildIssueListRequestedFields(context),
                cancellationToken)
            .ConfigureAwait(false);
        return await MapPeriodIssuesAsync(issues, null, context, IsBugReport(issueTypes), cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<IssueListItem>> GetIssuesMovedToDoneThisMonthAsync(
        ProjectKey projectKey,
        StatusName doneStatusName,
        IReadOnlyList<IssueTypeName> issueTypes,
        CancellationToken cancellationToken,
        JiraFieldName? reporducedOnProdFieldName = null,
        bool includeIssueLinks = false)
    {
        var jql = _jqlFacade.BuildMovedToDoneIssuesQuery(projectKey, doneStatusName, issueTypes);
        var context = await CreateIssueListMappingContextAsync(
                reporducedOnProdFieldName,
                cancellationToken,
                includeIssueLinks)
            .ConfigureAwait(false);
        var issues = await _searchExecutor
            .SearchIssuesAsync(
                jql,
                BuildIssueListRequestedFields(context, includeStatus: true),
                cancellationToken)
            .ConfigureAwait(false);
        return await MapPeriodIssuesAsync(issues, doneStatusName, context, IsBugReport(issueTypes), cancellationToken)
            .ConfigureAwait(false);
    }

    private bool IsBugReport(IReadOnlyList<IssueTypeName> types) =>
        types.Count > 0 && types.SequenceEqual(_settings.BugIssueNames);

    private async Task<IReadOnlyList<IssueListItem>> MapPeriodIssuesAsync(
        IReadOnlyList<JiraIssueKeyResponse> candidates,
        StatusName? finishedStatus,
        IssueListMappingContext? context,
        bool bugReport,
        CancellationToken cancellationToken)
    {
        var window = _runContext.GetWindow(_settings.ReportPeriod);
        var restoreDetails = bugReport || context is not null;
        var rows = new List<IssueListItem>();
        var changedLater = new List<JiraIssueKeyResponse>();
        foreach (var issue in candidates.Where(static i => !string.IsNullOrWhiteSpace(i.Key))
                     .DistinctBy(static i => i.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (finishedStatus is null
                && !window.Includes(issue.Fields?.Created.ParseNullableDateTimeOffset()))
            {
                continue;
            }

            var updated = issue.Fields?.Updated.ParseNullableDateTimeOffset();
            if ((finishedStatus.HasValue || restoreDetails) && !window.Observed(updated))
            {
                changedLater.Add(issue);
            }
            else if (finishedStatus is null || (window.Includes(updated)
                && string.Equals(issue.Fields?.Status?.Name, finishedStatus.Value.Value, StringComparison.OrdinalIgnoreCase)))
            {
                rows.Add(JiraSearchIssueMapper.ToIssueListItem(issue, context, finishedStatus));
            }
        }

        foreach (var batch in changedLater.Chunk(CHANGELOG_BATCH_SIZE))
        {
            var keys = batch.Select(static issue => new IssueKey(issue.Key!)).ToArray();
            // Jira's Link changes have no field id and are returned only by unfiltered bulk history.
            var histories = restoreDetails
                ? await _searchExecutor.GetIssueChangelogsAsync(keys, [], cancellationToken).ConfigureAwait(false)
                : await _searchExecutor.GetIssueChangelogsAsync(keys, cancellationToken).ConfigureAwait(false);
            foreach (var issue in batch)
            {
                if (issue.Id is null || !histories.TryGetValue(issue.Id, out var history))
                {
                    if (finishedStatus.HasValue)
                    {
                        throw new JiraResponseException($"Missing status history for {issue.Key}.");
                    }

                    history = [];
                }

                if (finishedStatus is { } status && !IsFinishedAt(history, status, window))
                {
                    continue;
                }

                var row = JiraSearchIssueMapper.ToIssueListItem(issue, context, finishedStatus);
                rows.Add(restoreDetails ? JiraHistoricalIssueDetails.Restore(row, history, context, window) : row);
            }
        }

        return [.. rows.OrderBy(static row => row.Key.Value, StringComparer.OrdinalIgnoreCase)];
    }

    private static bool IsFinishedAt(IReadOnlyList<JiraHistoryResponse> history, StatusName status, ReportWindow window)
    {
        var (at, change) = JiraFieldHistory.Through(history, "status", window).LastOrDefault();
        return change is not null && window.Includes(at)
            && string.Equals(change.ToStatus, status.Value, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<StatusIssueTypeSummary>> GetIssueCountsByStatusExcludingDoneAndRejectAsync(
        ProjectKey projectKey,
        StatusName doneStatusName,
        StatusName? rejectStatusName,
        CancellationToken cancellationToken)
    {
        var jql = _jqlFacade.BuildIssueCountsByStatusExcludingDoneAndRejectQuery(
            projectKey,
            doneStatusName,
            rejectStatusName);
        var issues = await _searchExecutor
            .SearchIssuesAsync(jql, JiraSearchFields.From("status", "issuetype"), cancellationToken)
            .ConfigureAwait(false);
        return JiraSearchIssueMapper.ToStatusIssueTypeSummaries(issues);
    }

    private async Task<IssueListMappingContext?> CreateIssueListMappingContextAsync(
        JiraFieldName? reporducedOnProdFieldName,
        CancellationToken cancellationToken,
        bool includeIssueLinks = false)
    {
        if (reporducedOnProdFieldName is null && !includeIssueLinks)
        {
            return null;
        }

        if (reporducedOnProdFieldName is null)
        {
            return new IssueListMappingContext(null, null, includeIssueLinks);
        }

        var fieldId = await _fieldResolver
            .TryResolveFieldIdAsync(reporducedOnProdFieldName, cancellationToken)
            .ConfigureAwait(false);
        return new IssueListMappingContext(fieldId, reporducedOnProdFieldName, includeIssueLinks);
    }

    private static JiraSearchFields BuildIssueListRequestedFields(IssueListMappingContext? context, bool includeStatus = false)
    {
        var fields = new List<string> { "key", "summary", "created", "priority", "updated" };
        if (includeStatus)
        {
            fields.Add("status");
        }

        if (context?.ReporducedOnProdFieldId is { } fieldId)
        {
            fields.Add(fieldId.Value);
        }
        else if (context?.ReporducedOnProdFieldName is { } fieldName)
        {
            fields.Add(fieldName.Value);
        }

        if (context?.IncludeIssueLinks == true)
        {
            fields.Add("issuelinks");
        }

        return JiraSearchFields.From([.. fields]);
    }
    private const int CHANGELOG_BATCH_SIZE = 1000;
    private readonly AppSettings _settings;
    private readonly ReportRunContext _runContext;
    private readonly IJiraSearchExecutor _searchExecutor;
    private readonly IJiraJqlFacade _jqlFacade;
    private readonly IJiraFieldResolver _fieldResolver;
}

