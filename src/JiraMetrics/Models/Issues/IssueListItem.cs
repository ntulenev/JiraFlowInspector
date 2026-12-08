using JiraMetrics.Models.ValueObjects;

namespace JiraMetrics.Models;

/// <summary>
/// Represents a lightweight issue list row.
/// </summary>
public sealed record IssueListItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="IssueListItem"/> class.
    /// </summary>
    /// <param name="key">Issue key.</param>
    /// <param name="title">Issue title.</param>
    /// <param name="createdAt">Optional issue creation timestamp.</param>
    /// <param name="reporducedOnProd">Whether the issue was reproduced on production.</param>
    /// <param name="priority">Optional issue priority.</param>
    /// <param name="issueLinks">Optional linked issues.</param>
    /// <param name="issueType">Optional issue type name.</param>
    /// <param name="assignee">Optional assignee display name.</param>
    /// <param name="status">Optional status name.</param>
    public IssueListItem(
        IssueKey key,
        IssueSummary title,
        DateTimeOffset? createdAt = null,
        bool reporducedOnProd = false,
        string? priority = null,
        IReadOnlyList<IssueLinkItem>? issueLinks = null,
        string? issueType = null,
        string? assignee = null,
        string? status = null)
    {
        Key = key;
        Title = title;
        CreatedAt = createdAt;
        ReporducedOnProd = reporducedOnProd;
        Priority = string.IsNullOrWhiteSpace(priority) ? null : priority.Trim();
        IssueLinks = issueLinks is null ? [] : [.. issueLinks];
        IssueType = NormalizeOptionalValue(issueType);
        Assignee = NormalizeOptionalValue(assignee);
        Status = NormalizeOptionalValue(status);
    }

    /// <summary>
    /// Gets issue key.
    /// </summary>
    public IssueKey Key { get; }

    /// <summary>
    /// Gets issue title.
    /// </summary>
    public IssueSummary Title { get; }

    /// <summary>
    /// Gets optional issue creation timestamp.
    /// </summary>
    public DateTimeOffset? CreatedAt { get; }

    /// <summary>
    /// Gets a value indicating whether the issue was reproduced on production.
    /// </summary>
    public bool ReporducedOnProd { get; internal init; }

    /// <summary>
    /// Gets optional issue priority.
    /// </summary>
    public string? Priority { get; internal init; }

    /// <summary>
    /// Gets linked issues.
    /// </summary>
    public IReadOnlyList<IssueLinkItem> IssueLinks { get; internal init; }

    /// <summary>
    /// Gets optional issue type name.
    /// </summary>
    public string? IssueType { get; }

    /// <summary>
    /// Gets optional assignee display name.
    /// </summary>
    public string? Assignee { get; }

    /// <summary>
    /// Gets optional status name.
    /// </summary>
    public string? Status { get; }

    private static string? NormalizeOptionalValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
