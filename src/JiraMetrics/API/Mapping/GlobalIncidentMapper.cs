using System.Globalization;
using System.Text.Json;

using JiraMetrics.API.FieldResolution;
using JiraMetrics.Models;
using JiraMetrics.Models.ValueObjects;
using JiraMetrics.Transport.Models;

#pragma warning disable CS1591
namespace JiraMetrics.API.Mapping;

/// <summary>
/// Maps Jira search issues into global incident rows.
/// </summary>
public static class GlobalIncidentMapper
{
    /// <summary>
    /// Builds the Jira field set required to map global incidents.
    /// </summary>
    /// <param name="context">Resolved global incident field mapping.</param>
    /// <returns>The fields to request from Jira.</returns>
    public static JiraSearchFields BuildRequestedFields(GlobalIncidentMappingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var fields = new List<string>
        {
            "key",
            "summary"
        };

        foreach (var incidentStartField in context.IncidentStartFields)
        {
            AddFieldIfNeeded(fields, incidentStartField.FieldId);
        }

        foreach (var incidentRecoveryField in context.IncidentRecoveryFields)
        {
            AddFieldIfNeeded(fields, incidentRecoveryField.FieldId);
        }

        AddFieldIfNeeded(fields, context.ImpactFieldId);
        AddFieldIfNeeded(fields, context.UrgencyFieldId);

        foreach (var additionalFieldId in context.AdditionalFieldIds.Values)
        {
            AddFieldIfNeeded(fields, additionalFieldId);
        }

        return new JiraSearchFields(fields);
    }

    /// <summary>
    /// Maps Jira issues to global incident report items.
    /// </summary>
    /// <param name="issues">Jira issues returned by the search.</param>
    /// <param name="context">Resolved global incident field mapping.</param>
    /// <returns>Mapped, de-duplicated, and chronologically ordered incident items.</returns>
    public static IReadOnlyList<GlobalIncidentItem> MapIssues(
        IReadOnlyList<JiraIssueKeyResponse> issues,
        GlobalIncidentMappingContext context)
    {
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(context);

        var incidents = issues
            .Where(static issue => !string.IsNullOrWhiteSpace(issue.Key))
            .Select(issue =>
            {
                var startedAt = TryParseConfiguredDateTimeField(issue.Fields, context.IncidentStartFields, context.CalendarTimeZone);
                if (startedAt is not { } start || context.Window?.Includes(start) == false)
                {
                    return null;
                }

                var recoveredAt = TryParseConfiguredDateTimeField(
                    issue.Fields,
                    context.IncidentRecoveryFields,
                    context.CalendarTimeZone);
                var impact = ResolveFieldDisplayValue(
                    issue.Fields,
                    context.ImpactFieldId,
                    context.ImpactFieldName);
                var urgency = ResolveFieldDisplayValue(
                    issue.Fields,
                    context.UrgencyFieldId,
                    context.UrgencyFieldName);
                var additionalFields = ResolveAdditionalFieldValues(issue.Fields, context.AdditionalFieldIds);

                return new GlobalIncidentItem(
                    new IssueKey(issue.Key!.Trim()),
                    new IssueSummary(
                        string.IsNullOrWhiteSpace(issue.Fields?.Summary)
                            ? "No summary"
                            : issue.Fields.Summary),
                    startedAt,
                    recoveredAt is { } recovery && context.Window?.Observed(recovery) == false ? null : recoveredAt,
                    impact,
                    urgency,
                    additionalFields);
            })
            .Where(static item => item is not null)
            .Cast<GlobalIncidentItem>();

        return [.. incidents
            .DistinctBy(static incident => incident.Key.Value, StringComparer.OrdinalIgnoreCase)
            .OrderBy(static incident => incident.IncidentStartUtc)
            .ThenBy(static incident => incident.Key.Value, StringComparer.OrdinalIgnoreCase)];
    }

    private static void AddFieldIfNeeded(List<string> fields, JiraFieldId? fieldId)
    {
        if (fieldId is { } resolvedFieldId)
        {
            fields.Add(resolvedFieldId.Value);
        }
    }

    private static DateTimeOffset? TryParseConfiguredDateTimeField(
        JiraIssueFieldsResponse? fields,
        IReadOnlyList<ResolvedJiraField> fieldCandidates,
        TimeZoneInfo calendarTimeZone)
    {
        foreach (var fieldCandidate in fieldCandidates)
        {
            var resolvedDateTime = TryParseConfiguredDateTimeField(
                fields,
                fieldCandidate.FieldId,
                fieldCandidate.FieldName,
                calendarTimeZone);
            if (resolvedDateTime.HasValue)
            {
                return resolvedDateTime;
            }
        }

        return null;
    }

    private static DateTimeOffset? TryParseConfiguredDateTimeField(
        JiraIssueFieldsResponse? fields,
        JiraFieldId? fieldId,
        JiraFieldName? fieldName,
        TimeZoneInfo calendarTimeZone)
    {
        if (fields?.AdditionalFields is null || fields.AdditionalFields.Count == 0)
        {
            return null;
        }

        if (!JiraFieldValueParser.TryGetValue(
            fields.AdditionalFields,
            fieldId?.Value,
            fieldName?.Value,
            out var rawDateTime))
        {
            return null;
        }

        var resolvedValues = JiraFieldValueParser.Parse(rawDateTime);
        if (resolvedValues.Count == 0 || string.IsNullOrWhiteSpace(resolvedValues[0]))
        {
            return null;
        }

        var resolvedValue = resolvedValues[0];

        if (DateOnly.TryParseExact(resolvedValue, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), calendarTimeZone);
        }

        if (DateTimeOffset.TryParseExact(
                resolvedValue,
                "yyyy-MM-dd HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var exactUtcDateTime))
        {
            return exactUtcDateTime;
        }

        if (DateTimeOffset.TryParse(
                resolvedValue,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsedDateTime))
        {
            return parsedDateTime;
        }

        return null;
    }

    private static string? ResolveFieldDisplayValue(
        JiraIssueFieldsResponse? fields,
        JiraFieldId? fieldId,
        JiraFieldName? fieldName)
    {
        if (fields?.AdditionalFields is null || fields.AdditionalFields.Count == 0)
        {
            return null;
        }

        if (!JiraFieldValueParser.TryGetValue(
            fields.AdditionalFields,
            fieldId?.Value,
            fieldName?.Value,
            out var rawValue))
        {
            return null;
        }

        var parsedValues = JiraFieldValueParser.Parse(rawValue);
        if (parsedValues.Count > 0)
        {
            return string.Join(", ", parsedValues);
        }

        var rawPayload = rawValue.ValueKind == JsonValueKind.String
            ? rawValue.GetString()
            : rawValue.GetRawText();
        return string.IsNullOrWhiteSpace(rawPayload) ? null : rawPayload.Trim();
    }

    private static Dictionary<string, string?> ResolveAdditionalFieldValues(
        JiraIssueFieldsResponse? fields,
        IReadOnlyDictionary<JiraFieldName, JiraFieldId?> additionalFieldIds)
    {
        if (additionalFieldIds.Count == 0)
        {
            return new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        }

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (fieldName, fieldId) in additionalFieldIds)
        {
            values[fieldName.Value] = ResolveFieldDisplayValue(fields, fieldId, fieldName);
        }

        return values;
    }

}
#pragma warning restore CS1591

