using JiraMetrics.Models;
using JiraMetrics.Models.ValueObjects;

namespace JiraMetrics.API;

/// <summary>
/// Loads information about the authenticated Jira user.
/// </summary>
internal sealed class JiraUserClient : IJiraUserClient
{

    public JiraUserClient(IJiraSearchExecutor searchExecutor, ReportRunContext runContext)
    {
        ArgumentNullException.ThrowIfNull(searchExecutor);
        _searchExecutor = searchExecutor;
        _runContext = runContext ?? throw new ArgumentNullException(nameof(runContext));
    }

    public async Task<JiraAuthUser> GetCurrentUserAsync(CancellationToken cancellationToken)
    {
        var response = await _searchExecutor
            .GetCurrentUserAsync(cancellationToken)
            .ConfigureAwait(false);
        if (response is null)
        {
            throw new JiraResponseException("Jira user response is empty.");
        }

        if (response.TimeZone is null || !TimeZoneInfo.TryFindSystemTimeZoneById(response.TimeZone, out var timeZone))
        {
            throw new JiraResponseException("The Jira profile time zone is missing or unrecognized.");
        }

        _runContext.JiraTimeZone = timeZone;
        var displayName =
            response.DisplayName
            ?? response.EmailAddress
            ?? response.AccountId
            ?? "unknown";
        return new JiraAuthUser(new UserDisplayName(displayName), response.EmailAddress, response.AccountId);
    }
    private readonly ReportRunContext _runContext;
    private readonly IJiraSearchExecutor _searchExecutor;
}

