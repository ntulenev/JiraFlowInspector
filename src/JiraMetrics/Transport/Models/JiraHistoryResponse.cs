using System.Text.Json.Serialization;

namespace JiraMetrics.Transport.Models;

/// <summary>
/// Jira changelog history DTO.
/// </summary>
public sealed class JiraHistoryResponse
{
    /// <summary>
    /// Gets the change group id used to order events with the same timestamp.
    /// </summary>
    [JsonPropertyName("id")]
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public long Id { get; init; }

    /// <summary>
    /// Gets history creation timestamp.
    /// </summary>
    [JsonPropertyName("created")]
    public string? Created { get; init; }

    /// <summary>
    /// Gets history items.
    /// </summary>
    [JsonPropertyName("items")]
    public IReadOnlyList<JiraHistoryItemResponse> Items { get; init; } = [];
}
