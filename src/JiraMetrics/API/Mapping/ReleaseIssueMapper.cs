using System.Globalization;
using System.Text.Json;

using JiraMetrics.API.FieldResolution;
using JiraMetrics.Models;
using JiraMetrics.Models.ValueObjects;
using JiraMetrics.Transport.Models;

#pragma warning disable CS1591
namespace JiraMetrics.API.Mapping;

/// <summary>
/// Maps Jira search issues into release issue rows.
/// </summary>
public static class ReleaseIssueMapper
{
    /// <summary>
    /// Builds the Jira field set required to map release issues.
    /// </summary>
    /// <param name="context">Resolved release issue field mapping.</param>
    /// <returns>The fields to request from Jira.</returns>
    public static JiraSearchFields BuildRequestedFields(ReleaseIssueMappingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var fields = new List<string>
        {
            "key",
            "summary",
            "status",
            "issuelinks",
            context.ReleaseFieldId.Value
        };

        if (context.ComponentsFieldId is { } componentsFieldId)
        {
            fields.Add(componentsFieldId.Value);
        }

        foreach (var hotFixFieldId in context.HotFixRules
            .Select(static rule => rule.FieldId)
            .Where(static fieldId => fieldId is not null)
            .Select(static fieldId => fieldId!.Value.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            fields.Add(hotFixFieldId);
        }

        if (context.RollbackFieldId is { } rollbackFieldId)
        {
            fields.Add(rollbackFieldId.Value);
        }

        if (context.EnvironmentFieldId is { } environmentFieldId)
        {
            fields.Add(environmentFieldId.Value);
        }

        if (context.ComponentsFieldId is not null || context.ComponentsFieldName is not null)
        {
            fields.Add("components");
        }

        return new JiraSearchFields(fields);
    }

    /// <summary>
    /// Maps Jira issues to release report items.
    /// </summary>
    /// <param name="issues">Jira issues returned by the search.</param>
    /// <param name="context">Resolved release issue field mapping.</param>
    /// <returns>Mapped, de-duplicated, and chronologically ordered release items.</returns>
    public static IReadOnlyList<ReleaseIssueItem> MapIssues(
        IReadOnlyList<JiraIssueKeyResponse> issues,
        ReleaseIssueMappingContext context)
    {
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(context);

        var mapped = issues
            .Where(static issue => !string.IsNullOrWhiteSpace(issue.Key))
            .Select(issue =>
            {
                var releaseDate = TryParseReleaseDate(
                    issue.Fields,
                    context.ReleaseFieldId,
                    context.ReleaseDateFieldName,
                    context.CalendarTimeZone);
                var status = StatusName.FromNullable(issue.Fields?.Status?.Name);
                var tasks = CountAllLinkedTasks(issue.Fields);
                var componentNames = ResolveComponentNames(
                    issue.Fields,
                    context.ComponentsFieldId,
                    context.ComponentsFieldName);
                var environmentNames = ResolveEnvironmentNames(
                    issue.Fields,
                    context.EnvironmentFieldId,
                    context.EnvironmentFieldName);
                var rollbackType = ResolveRollbackPayload(
                    issue.Fields,
                    context.RollbackFieldId,
                    context.RollbackFieldName);
                var isHotFix = IsHotFixRelease(issue.Fields, context.HotFixRules);

                return (
                    key: new IssueKey(issue.Key!.Trim()),
                    title: new IssueSummary(
                        string.IsNullOrWhiteSpace(issue.Fields?.Summary)
                            ? "No summary"
                            : issue.Fields.Summary),
                    releaseDate,
                    status,
                    tasks,
                    componentNames,
                    environmentNames,
                    rollbackType,
                    isHotFix);
            })
            .Where(static item => item.releaseDate.HasValue)
            .Select(item => new ReleaseIssueItem(
                item.key,
                item.title,
                item.releaseDate!.Value,
                item.tasks,
                item.componentNames.Count,
                item.status,
                item.componentNames,
                item.environmentNames,
                item.rollbackType,
                item.isHotFix));

        return [.. mapped
            .DistinctBy(static issue => issue.Key.Value, StringComparer.OrdinalIgnoreCase)
            .OrderBy(static issue => issue.ReleaseDate)
            .ThenBy(static issue => issue.Key.Value, StringComparer.OrdinalIgnoreCase)];
    }

    private static DateOnly? TryParseReleaseDate(
        JiraIssueFieldsResponse? fields,
        JiraFieldId releaseFieldId,
        JiraFieldName releaseDateFieldName,
        TimeZoneInfo calendarTimeZone)
    {
        if (fields?.AdditionalFields is null || fields.AdditionalFields.Count == 0)
        {
            return null;
        }

        if (!fields.AdditionalFields.TryGetValue(releaseFieldId.Value, out var rawDate)
            && !fields.AdditionalFields.TryGetValue(releaseDateFieldName.Value, out rawDate))
        {
            return null;
        }

        if (rawDate.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        if (rawDate.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var value = rawDate.GetString();
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        if (DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var timestamp))
        {
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timestamp, calendarTimeZone).DateTime);
        }

        return null;
    }

    private static IReadOnlyList<string> ResolveComponentNames(
        JiraIssueFieldsResponse? fields,
        JiraFieldId? componentsFieldId,
        JiraFieldName? componentsFieldName)
    {
        if (fields?.AdditionalFields is null || fields.AdditionalFields.Count == 0)
        {
            return [];
        }

        if (JiraFieldValueParser.TryGetValue(
            fields.AdditionalFields,
            componentsFieldId?.Value,
            componentsFieldName?.Value,
            out var rawComponents))
        {
            var resolvedValues = ComponentValueReader.Read(rawComponents);
            if (resolvedValues.Count > 0)
            {
                return resolvedValues;
            }
        }

        if (fields.AdditionalFields.TryGetValue("components", out var standardComponents))
        {
            return ComponentValueReader.Read(standardComponents);
        }

        return [];
    }

    private static IReadOnlyList<string> ResolveEnvironmentNames(
        JiraIssueFieldsResponse? fields,
        JiraFieldId? environmentFieldId,
        JiraFieldName? environmentFieldName)
    {
        if (fields?.AdditionalFields is null || fields.AdditionalFields.Count == 0)
        {
            return [];
        }

        if (!JiraFieldValueParser.TryGetValue(
            fields.AdditionalFields,
            environmentFieldId?.Value,
            environmentFieldName?.Value,
            out var rawEnvironments))
        {
            return [];
        }

        return JiraFieldValueParser.Parse(rawEnvironments);
    }

    private static int CountAllLinkedTasks(JiraIssueFieldsResponse? fields)
    {
        if (fields?.IssueLinks.Count is not > 0)
        {
            return 0;
        }

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var link in fields.IssueLinks)
        {
            if (link is null)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(link.InwardIssue?.Key))
            {
                _ = keys.Add(link.InwardIssue.Key.Trim());
            }

            if (!string.IsNullOrWhiteSpace(link.OutwardIssue?.Key))
            {
                _ = keys.Add(link.OutwardIssue.Key.Trim());
            }
        }

        return keys.Count;
    }

    private static bool IsHotFixRelease(
        JiraIssueFieldsResponse? fields,
        IReadOnlyList<ResolvedHotFixRule> hotFixRules)
    {
        if (fields?.AdditionalFields is null || fields.AdditionalFields.Count == 0 || hotFixRules.Count == 0)
        {
            return false;
        }

        foreach (var hotFixRule in hotFixRules)
        {
            if (!JiraFieldValueParser.TryGetValue(
                fields.AdditionalFields,
                hotFixRule.FieldId?.Value,
                hotFixRule.FieldName.Value,
                out var rawValue))
            {
                continue;
            }

            if (JiraFieldValueParser.Parse(rawValue)
                .Select(JiraFieldValue.FromNullable)
                .Where(static value => value is not null)
                .Select(static value => value!.Value)
                .Any(hotFixRule.Values.Contains))
            {
                return true;
            }
        }

        return false;
    }

    private static string? ResolveRollbackPayload(
        JiraIssueFieldsResponse? fields,
        JiraFieldId? rollbackFieldId,
        JiraFieldName rollbackFieldName)
    {
        if (fields?.AdditionalFields is null || fields.AdditionalFields.Count == 0)
        {
            return null;
        }

        if (!JiraFieldValueParser.TryGetValue(
            fields.AdditionalFields,
            rollbackFieldId?.Value,
            rollbackFieldName.Value,
            out var rawRollback))
        {
            return null;
        }

        if (rawRollback.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return null;
        }

        var parsedValues = JiraFieldValueParser.Parse(rawRollback);
        if (parsedValues.Count > 0)
        {
            return string.Join(", ", parsedValues);
        }

        var rawPayload = rawRollback.ValueKind == JsonValueKind.String
            ? rawRollback.GetString()
            : rawRollback.GetRawText();
        return string.IsNullOrWhiteSpace(rawPayload) ? null : rawPayload.Trim();
    }

}
#pragma warning restore CS1591

