using JiraMetrics.API.Mapping;
using JiraMetrics.Helpers;
using JiraMetrics.Models;
using JiraMetrics.Models.Configuration;
using JiraMetrics.Models.ValueObjects;
using JiraMetrics.Transport.Models;

using Microsoft.Extensions.Options;

namespace JiraMetrics.API;

/// <summary>
/// Loads Jira datasets for specialized report sections.
/// </summary>
internal sealed class JiraReportDataClient : IJiraReportDataClient
{

    public JiraReportDataClient(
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
        _period = settings.Value.ReportPeriod;
        _runContext = runContext ?? throw new ArgumentNullException(nameof(runContext));
    }

    public async Task<IReadOnlyList<ReleaseIssueItem>> GetReleaseIssuesForMonthAsync(
        ReleaseIssueReadRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var releaseFieldId = await _fieldResolver
            .ResolveFieldIdAsync(request.ReleaseDateFieldName, cancellationToken)
            .ConfigureAwait(false);
        var componentsFieldId = await _fieldResolver
            .TryResolveFieldIdAsync(request.ComponentsFieldName, cancellationToken)
            .ConfigureAwait(false);
        var resolvedHotFixRules = await _fieldResolver
            .ResolveHotFixRulesAsync(request.HotFixRules, cancellationToken)
            .ConfigureAwait(false);
        var rollbackFieldId = await _fieldResolver
            .TryResolveFieldIdAsync(request.RollbackFieldName, cancellationToken)
            .ConfigureAwait(false);
        var environmentFieldId = await _fieldResolver
            .TryResolveFieldIdAsync(request.EnvironmentFilter?.FieldName, cancellationToken)
            .ConfigureAwait(false);

        var jql = _jqlFacade.BuildReleaseIssuesQuery(request);
        var context = new ReleaseIssueMappingContext(
            releaseFieldId,
            request.ReleaseDateFieldName,
            componentsFieldId,
            request.ComponentsFieldName,
            resolvedHotFixRules,
            rollbackFieldId,
            request.RollbackFieldName,
            environmentFieldId,
            request.EnvironmentFilter?.FieldName)
        {
            CalendarTimeZone = _runContext.JiraTimeZone
        };
        var issues = await _searchExecutor
            .SearchIssuesAsync(
                jql,
                ReleaseIssueMapper.BuildRequestedFields(context),
                cancellationToken)
            .ConfigureAwait(false);

        return [.. ReleaseIssueMapper.MapIssues(issues, context)
            .Where(item => item.ReleaseDate >= _period.Start && item.ReleaseDate < _period.EndExclusive)];
    }

    public async Task<IReadOnlyList<ArchTaskItem>> GetArchTasksAsync(
        ArchTasksReportSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var window = _runContext.GetWindow(_period);
        var candidates = new Dictionary<string, JiraIssueKeyResponse>(StringComparer.OrdinalIgnoreCase);
        var matchingStates = new Dictionary<string, HashSet<ArchTaskResolutionState>>(StringComparer.OrdinalIgnoreCase);
        var queries = Enum.GetValues<ArchTaskResolutionState>().GroupBy(state => settings.ForResolutionState(_period, state));
        foreach (var query in queries)
        {
            var issues = await _searchExecutor.SearchIssuesAsync(
                _jqlFacade.BuildArchTasksQuery(query.Key),
                JiraSearchFields.From("key", "summary", "created", "resolutiondate", "updated"),
                cancellationToken).ConfigureAwait(false);
            foreach (var issue in issues)
            {
                if (string.IsNullOrWhiteSpace(issue.Key)
                    || issue.Fields?.Created.ParseNullableDateTimeOffset() is not { } created || !window.Observed(created))
                {
                    continue;
                }

                var key = issue.Key.Trim();
                candidates[key] = issue;
                if (!matchingStates.TryGetValue(key, out var states))
                {
                    states = [];
                    matchingStates.Add(key, states);
                }

                states.UnionWith(query);
            }
        }

        var resolutions = new Dictionary<string, DateTimeOffset?>(StringComparer.OrdinalIgnoreCase);
        var changedLater = candidates.Values.Where(issue => issue.Fields?.Updated.ParseNullableDateTimeOffset() is { } updated
            && !window.Observed(updated));
        foreach (var batch in changedLater.Chunk(CHANGELOG_BATCH_SIZE))
        {
            var keys = batch.Select(static issue => new IssueKey(issue.Key!)).ToArray();
            var histories = await _searchExecutor.GetIssueChangelogsAsync(keys, _resolutionFields, cancellationToken)
                .ConfigureAwait(false);
            foreach (var issue in batch)
            {
                if (issue.Id is not null && histories.TryGetValue(issue.Id, out var history))
                {
                    var (at, change) = JiraFieldHistory.Through(history, "resolution", window).LastOrDefault();
                    if (change is not null)
                    {
                        resolutions[issue.Key!.Trim()] = string.IsNullOrWhiteSpace(change.ToStatus) ? null : at;
                    }
                }
            }
        }

        return [.. JiraSearchIssueMapper.ToArchTaskItems([.. candidates.Values], window, resolutions)
            .Where(task => matchingStates[task.Key.Value].Contains(task.GetResolutionState(window)))];
    }

    public async Task<IReadOnlyList<IssueListItem>> GetUnresolved30DaysTasksAsync(
        Unresolved30DaysTasksReportSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var issues = await _searchExecutor
            .SearchIssuesAsync(
                new JqlQuery(settings.Jql),
                JiraSearchFields.From("key", "summary", "created", "issuetype", "assignee", "status"),
                cancellationToken)
            .ConfigureAwait(false);

        return JiraSearchIssueMapper.ToIssueListItems(issues, context: null);
    }

    public async Task<IReadOnlyList<RoadmapItem>> GetRoadmapItemsAsync(
        RoadmapReportSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var roadmapFieldId = await _fieldResolver
            .ResolveFieldIdAsync(new JiraFieldName(settings.RoadmapFieldName), cancellationToken)
            .ConfigureAwait(false);
        var startDateField = await ResolveRoadmapDateFieldAsync(
            settings.StartDateFieldName,
            cancellationToken).ConfigureAwait(false);
        var endDateField = await ResolveRoadmapDateFieldAsync(
            settings.EndDateFieldName,
            cancellationToken).ConfigureAwait(false);
        var context = new RoadmapMappingContext(
            roadmapFieldId,
            startDateField,
            endDateField);
        var issues = await _searchExecutor
            .SearchIssuesAsync(
                new JqlQuery(settings.Jql),
                RoadmapItemMapper.BuildRequestedFields(context),
                cancellationToken)
            .ConfigureAwait(false);

        return RoadmapItemMapper.MapIssues(issues, context);
    }

    public async Task<IReadOnlyList<GlobalIncidentItem>> GetGlobalIncidentsForMonthAsync(
        GlobalIncidentsReportSettings settings,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var startFields = await _fieldResolver.ResolveDateFieldsAsync(
            new JiraFieldName(settings.IncidentStartFieldName),
            JiraFieldName.FromNullable(settings.IncidentStartFallbackFieldName),
            cancellationToken).ConfigureAwait(false);
        var recoveryFields = await _fieldResolver.ResolveDateFieldsAsync(
            new JiraFieldName(settings.IncidentRecoveryFieldName),
            JiraFieldName.FromNullable(settings.IncidentRecoveryFallbackFieldName),
            cancellationToken).ConfigureAwait(false);
        var impactFieldId = await _fieldResolver
            .TryResolveFieldIdAsync(new JiraFieldName(settings.ImpactFieldName), cancellationToken)
            .ConfigureAwait(false);
        var urgencyFieldId = await _fieldResolver
            .TryResolveFieldIdAsync(new JiraFieldName(settings.UrgencyFieldName), cancellationToken)
            .ConfigureAwait(false);

        var additionalFieldIds = new Dictionary<JiraFieldName, JiraFieldId?>();
        foreach (var additionalFieldName in settings.AdditionalFieldNames)
        {
            var fieldName = new JiraFieldName(additionalFieldName);
            additionalFieldIds[fieldName] = await _fieldResolver
                .TryResolveFieldIdAsync(fieldName, cancellationToken)
                .ConfigureAwait(false);
        }

        var jql = _jqlFacade.BuildGlobalIncidentsQuery(settings, startFields);
        var context = new GlobalIncidentMappingContext(
            startFields,
            recoveryFields,
            impactFieldId,
            new JiraFieldName(settings.ImpactFieldName),
            urgencyFieldId,
            new JiraFieldName(settings.UrgencyFieldName),
            additionalFieldIds)
        {
            Window = _runContext.GetWindow(_period),
            CalendarTimeZone = _runContext.JiraTimeZone
        };
        var issues = await _searchExecutor
            .SearchIssuesAsync(
                jql,
                GlobalIncidentMapper.BuildRequestedFields(context),
                cancellationToken)
            .ConfigureAwait(false);

        return GlobalIncidentMapper.MapIssues(issues, context);
    }

    private async Task<RoadmapDateFieldReference> ResolveRoadmapDateFieldAsync(
        string configuredField,
        CancellationToken cancellationToken)
    {
        if (RoadmapFieldReferenceParser.TryParseIntervalField(configuredField, out var intervalField))
        {
            return intervalField;
        }

        var fieldId = await _fieldResolver
            .ResolveFieldIdAsync(new JiraFieldName(configuredField), cancellationToken)
            .ConfigureAwait(false);
        return new RoadmapDateFieldReference(fieldId, null);
    }
    private const int CHANGELOG_BATCH_SIZE = 1000;
    private static readonly string[] _resolutionFields = ["resolution"];
    private readonly ReportPeriod _period;
    private readonly ReportRunContext _runContext;
    private readonly IJiraSearchExecutor _searchExecutor;
    private readonly IJiraJqlFacade _jqlFacade;
    private readonly IJiraFieldResolver _fieldResolver;
}
