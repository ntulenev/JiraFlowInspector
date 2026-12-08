using System.Text.Json.Serialization;

namespace JiraMetrics.Transport.Models;

/// <summary>
/// Jira changelog history item DTO.
/// </summary>
public sealed class JiraHistoryItemResponse
{
    /// <summary>
    /// Gets changed field name.
    /// </summary>
    [JsonPropertyName("field")]
    public string? Field { get; init; }

    /// <summary>
    /// Gets the stable Jira field identifier when supplied.
    /// </summary>
    [JsonPropertyName("fieldId")]
    public string? FieldId { get; init; }

    /// <summary>
    /// Gets the previous raw field value, including the key of a removed link.
    /// </summary>
    [JsonPropertyName("from")]
    public string? From { get; init; }

    /// <summary>
    /// Gets the new raw field value, including the key of an added link.
    /// </summary>
    [JsonPropertyName("to")]
    public string? To { get; init; }

    /// <summary>
    /// Gets previous status name.
    /// </summary>
    [JsonPropertyName("fromString")]
    public string? FromStatus { get; init; }

    /// <summary>
    /// Gets new status name.
    /// </summary>
    [JsonPropertyName("toString")]
    public string? ToStatus { get; init; }
}
