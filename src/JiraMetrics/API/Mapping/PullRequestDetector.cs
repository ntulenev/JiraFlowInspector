using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace JiraMetrics.API.Mapping;

/// <summary>
/// Detects pull request activity in Jira development field payloads.
/// </summary>
public static partial class PullRequestDetector
{
    /// <summary>
    /// Determines whether a raw Jira field contains pull request activity.
    /// </summary>
    /// <param name="rawValue">Raw Jira field value.</param>
    /// <returns><see langword="true" /> when pull request activity is present.</returns>
    public static bool HasPullRequest(JsonElement rawValue)
    {
        return rawValue.ValueKind switch
        {
            JsonValueKind.Object => rawValue.EnumerateObject().Any(static property =>
                property.Name.Equals(PULL_REQUEST, StringComparison.OrdinalIgnoreCase)
                    ? HasActivity(property.Value)
                    : HasPullRequest(property.Value)),
            JsonValueKind.Array => rawValue.EnumerateArray().Any(HasPullRequest),
            JsonValueKind.String => HasTextActivity(rawValue.GetString()!),
            JsonValueKind.Null or JsonValueKind.Undefined or JsonValueKind.False or JsonValueKind.True or JsonValueKind.Number => false,
            _ => false
        };
    }

    private static bool HasActivity(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => value.TryGetInt32(out var count) && count > 0,
        JsonValueKind.Array => value.GetArrayLength() > 0 && HasPositiveCountOrMarker(value.GetRawText()),
        JsonValueKind.Object => value.EnumerateObject().Any() && HasPositiveCountOrMarker(value.GetRawText()),
        JsonValueKind.String => HasTextCount(value.GetString()!),
        JsonValueKind.True => true,
        JsonValueKind.False or JsonValueKind.Null or JsonValueKind.Undefined => false,
        _ => false
    };

    private static bool HasTextCount(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)
            ? count > 0
            : !string.IsNullOrWhiteSpace(text) && HasPositiveCountOrMarker(text);

    private static bool HasTextActivity(string text)
    {
        foreach (Match marker in PullRequestMarkerPattern().Matches(text))
        {
            var start = marker.Index + marker.Length;
            if (!marker.Value.EndsWith('{'))
            {
                if (text.Trim().Equals(PULL_REQUEST, StringComparison.OrdinalIgnoreCase)
                    || (marker.Index == 0 && PullRequestCountPattern().IsMatch(text[start..])
                        && HasPositiveCountOrMarker(text[start..])))
                {
                    return true;
                }

                continue;
            }

            var depth = 1;
            var end = start;
            while (end < text.Length && depth > 0)
            {
                depth += text[end] switch
                {
                    '{' => 1,
                    '}' => -1,
                    _ => 0
                };
                end++;
            }

            if (HasPositiveCountOrMarker(text[start..end]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasPositiveCountOrMarker(string rawText)
    {
        var matches = PullRequestCountPattern().Matches(rawText);
        if (matches.Count == 0)
        {
            return true;
        }

        foreach (Match match in matches)
        {
            if (!int.TryParse(
                match.Groups[1].Value,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var count))
            {
                continue;
            }

            if (count > 0)
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex(@"\bpullrequest\b(?:""?\s*[:=]\s*\{)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PullRequestMarkerPattern();

    [GeneratedRegex(@"\b(?:stateCount|count)\s*""?\s*[:=]\s*""?(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PullRequestCountPattern();

    private const string PULL_REQUEST = "pullrequest";
}
