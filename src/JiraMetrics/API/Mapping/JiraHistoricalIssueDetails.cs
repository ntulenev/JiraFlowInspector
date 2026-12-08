using JiraMetrics.Helpers;
using JiraMetrics.Models;
using JiraMetrics.Models.ValueObjects;
using JiraMetrics.Transport.Models;

namespace JiraMetrics.API.Mapping;

/// <summary>
/// Reverses later Jira changes to recover the bug classification and test links at the reporting boundary.
/// </summary>
internal static class JiraHistoricalIssueDetails
{
    internal static IssueListItem Restore(IssueListItem row, IReadOnlyList<JiraHistoryResponse> history,
        IssueListMappingContext? context, ReportWindow window)
    {
        var priority = row.Priority;
        var onProduction = row.ReporducedOnProd;
        var links = row.IssueLinks.ToList();
        var later = history.Select(entry => (At: entry.Created.ParseNullableDateTimeOffset(), entry.Id, entry.Items))
            .Where(entry => entry.At is { } at && !window.Observed(at))
            .OrderByDescending(static entry => entry.At)
            .ThenByDescending(static entry => entry.Id);
        foreach (var change in later.SelectMany(static entry => entry.Items.Reverse()))
        {
            if (string.Equals(change.Field, "priority", StringComparison.OrdinalIgnoreCase))
            {
                priority = change.FromStatus;
            }
            else if (context?.ReporducedOnProdFieldName is { } marker
                && (string.Equals(change.Field, marker.Value, StringComparison.OrdinalIgnoreCase)
                    || (change.FieldId is not null && (change.FieldId == context.ReporducedOnProdFieldId?.Value
                        || change.FieldId == marker.Value))))
            {
                onProduction = change.FromStatus?.Trim('[', ']').Split(',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Any(JiraSearchIssueMapper.IsProductionValue) == true;
            }
            else if (context?.IncludeIssueLinks == true && string.Equals(change.Field, "Link", StringComparison.OrdinalIgnoreCase))
            {
                if (ParseLink(change.To, change.ToStatus) is { } added)
                {
                    _ = links.RemoveAll(link => SameLink(link, added));
                }

                if (ParseLink(change.From, change.FromStatus) is { } removed && !links.Exists(link => SameLink(link, removed)))
                {
                    links.Add(removed);
                }
            }
        }

        return row with { Priority = priority, ReporducedOnProd = onProduction, IssueLinks = links };
    }

    private static IssueLinkItem? ParseLink(string? reference, string? description)
    {
        if (string.IsNullOrWhiteSpace(reference) && string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        description = description?.Trim();
        if (description is not null)
        {
            var prefix = Array.Find(_linkPrefixes, value =>
                description.StartsWith(value, StringComparison.OrdinalIgnoreCase));
            var separator = description.LastIndexOf(' ');
            if (prefix is not null && separator > prefix.Length)
            {
                var key = description[(separator + 1)..];
                var relation = description[prefix.Length..separator].Trim();
                if (relation.Length > 0 && IsLinkedIssueKey(key, reference))
                {
                    return new IssueLinkItem(new IssueKey(key), relation);
                }
            }
        }

        throw new JiraMappingException("Cannot reconstruct the issue relation from Jira link history.");
    }

    private static bool IsLinkedIssueKey(string key, string? reference)
    {
        var separator = key.LastIndexOf('-');
        if (separator <= 0 || separator == key.Length - 1
            || !key[(separator + 1)..].All(char.IsAsciiDigit))
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(reference)
            || reference.All(char.IsAsciiDigit)
            || key.Equals(reference, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameLink(IssueLinkItem left, IssueLinkItem right) =>
        string.Equals(left.Key.Value, right.Key.Value, StringComparison.OrdinalIgnoreCase)
        && string.Equals(left.RelationName, right.RelationName, StringComparison.OrdinalIgnoreCase);

    private static readonly string[] _linkPrefixes = ["This work item ", "This issue "];
}
