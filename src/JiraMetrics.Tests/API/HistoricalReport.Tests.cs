using System.Text.Json;

using FluentAssertions;

using JiraMetrics.API;
using JiraMetrics.API.FieldResolution;
using JiraMetrics.API.Jql;
using JiraMetrics.API.Mapping;
using JiraMetrics.Logic;
using JiraMetrics.Models;
using JiraMetrics.Models.ValueObjects;
using JiraMetrics.Transport.Models;

using Moq;

namespace JiraMetrics.Tests.API;

public sealed class HistoricalReportTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NovemberCountsUseCreationAndFinalTransitionInJiraTime(bool useMonthLabel)
    {
        var period = useMonthLabel ? ReportPeriod.FromMonthLabel(new MonthLabel("2026-11"))
            : ReportPeriod.FromDateRange(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));
        var settings = JiraIssueSearchClientBehaviorTests.CreateSettings(reportPeriod: period);
        var run = DecemberRun();
        var rows = new[]
        {
            Issue("1", "2026-10-15T12:00:00Z"),
            Issue("2", "2026-11-30T22:59:59.999Z"),
            Issue("3", "2026-11-30T23:00:00Z"),
            Issue("4", "2026-10-31T23:00:00Z"),
            Issue("5", "2026-10-31T22:59:59.999Z")
        };
        var histories = new Dictionary<string, IReadOnlyList<JiraHistoryResponse>>
        {
            ["1"] = [Change("2026-10-31T23:00:00Z", "Open", "Done"),
                Change("2026-11-30T23:00:00Z", "Done", "Open")],
            ["2"] = [Change("2026-11-30T22:59:59.999Z", "Open", "Rejected"),
                Change("2026-12-03T10:00:00Z", "Rejected", "Done")],
            ["3"] = [Change("2026-11-30T23:00:00Z", "Open", "Done")],
            ["4"] = [Change("2026-11-10T12:00:00Z", "Open", "Done"),
                Change("2026-11-28T12:00:00Z", "Done", "Open"), Change("2026-12-05T12:00:00Z", "Open", "Done")],
            ["5"] = [Change("2026-10-31T22:59:59.999Z", "Open", "Done")]
        };

        var executor = new Mock<IJiraSearchExecutor>(MockBehavior.Strict);
        executor.Setup(e => e.SearchIssuesAsync(It.IsAny<JqlQuery>(), It.IsAny<JiraSearchFields>(), CancellationToken.None))
            .ReturnsAsync(rows);
        executor.Setup(e => e.GetIssueChangelogsAsync(It.IsAny<IReadOnlyList<IssueKey>>(), CancellationToken.None))
            .ReturnsAsync(histories);
        var jql = new JiraJqlFacade(new TeamTasksJqlBuilder(settings), new ReleaseIssuesJqlBuilder(settings),
            new ArchTasksJqlBuilder(settings), new GlobalIncidentsJqlBuilder(settings));
        var client = new JiraIssueSearchClient(executor.Object, jql, Mock.Of<IJiraFieldResolver>(), settings, run);
        var project = settings.Value.ProjectKey;
        var done = new StatusName("Done");

        var created = await client.GetIssuesCreatedThisMonthAsync(project, [], CancellationToken.None);
        var completed = await client.GetIssuesMovedToDoneThisMonthAsync(project, done, [], CancellationToken.None);
        var rejected = await client.GetIssuesMovedToDoneThisMonthAsync(project, new StatusName("Rejected"), [], CancellationToken.None);
        var keys = await client.GetIssueKeysMovedToDoneThisMonthAsync(project, done, new CreatedAfterDate("2026-10-01"), CancellationToken.None);
        var ratios = new IssueSearchSnapshot(created, completed, rejected).BuildRatioSnapshot();

        created.Select(i => i.Key.Value).Should().BeEquivalentTo("AAA-2", "AAA-4");
        completed.Should().ContainSingle().Which.Key.Value.Should().Be("AAA-1");
        rejected.Should().ContainSingle().Which.Status.Should().Be("Rejected");
        keys.Should().Equal(new IssueKey("AAA-1"));
        ratios.OpenIssues.Should().ContainSingle().Which.Key.Value.Should().Be("AAA-4");
        ratios.FinishedThisMonth.Value.Should().Be(2);
        executor.Verify(e => e.SearchIssuesAsync(It.Is<JqlQuery>(q =>
            q.Value.Contains("created >= \"2026-11-01\" AND created < \"2026-12-01\"", StringComparison.Ordinal)),
            It.IsAny<JiraSearchFields>(), CancellationToken.None), Times.Once);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("2026-12-05T12:00:00Z")]
    public void NovemberTimelineKeepsEarlierWorkAndStopsAtNovemberCompletion(string? currentResolution)
    {
        var settings = JiraIssueSearchClientBehaviorTests.CreateSettings(monthLabel: "2026-11");
        var mapper = new IssueTimelineMapper(new TransitionBuilder(settings), settings, DecemberRun());
        var response = new JiraIssueResponse
        {
            Fields = new JiraIssueFieldsResponse { Created = "2026-10-25T10:00:00Z", ResolutionDate = currentResolution },
            Changelog = new JiraChangelogResponse
            {
                Histories = [
                    Change("2026-10-28T10:00:00Z", "Open", "QA"),
                    Change("2026-11-30T22:59:59Z", "QA", "Done"),
                    Change("2026-11-30T23:00:00Z", "Done", "Open"),
                    Change("2026-12-05T12:00:00Z", "Open", "Done")]
            }
        };

        var issue = mapper.Map(response, new IssueKey("AAA-1"));

        issue.Transitions.Select(t => t.To.Value).Should().Equal("QA", "Done");
        issue.EndTime.Should().Be(new DateTimeOffset(2026, 11, 30, 22, 59, 59, TimeSpan.Zero));
        issue.TryBuildWorkDuration(new StatusName("Done")).Should().Be(issue.EndTime - issue.Created);
    }

    [Theory]
    [InlineData("QA-1", "QA-2")]
    [InlineData("10001", "10002")]
    [InlineData(null, null)]
    public async Task BugClassificationAndTestLinksAreRestoredAtTheBoundary(string? oldLink, string? newLink)
    {
        var settings = JiraIssueSearchClientBehaviorTests.CreateSettings(monthLabel: "2026-11");
        var marker = new JiraFieldName("On production");
        var id = new JiraFieldId("customfield_100");
        var issue = new JiraIssueKeyResponse
        {
            Id = "123",
            Key = "AAA-1",
            Fields = new JiraIssueFieldsResponse
            {
                Created = "2026-11-15T00:00:00Z",
                Updated = "2026-12-05T00:00:00Z",
                Priority = new JiraPriorityResponse { Name = "P1" },
                AdditionalFields = new Dictionary<string, JsonElement> { [id.Value] = JsonSerializer.SerializeToElement(true) },
                IssueLinks = [new JiraIssueLinkResponse
                {
                    OutwardIssue = new JiraIssueLinkIssueResponse { Key = "QA-2" },
                    Type = new JiraIssueLinkTypeResponse { Outward = "is tested by" }
                }]
            }
        };
        var histories = new Dictionary<string, IReadOnlyList<JiraHistoryResponse>>
        {
            ["123"] = [
                Change("2026-11-25T10:00:00Z", "Open", "Done"),
                new JiraHistoryResponse
                {
                    Created = "2026-11-30T23:00:00Z",
                    Items = [
                        new JiraHistoryItemResponse { Field = "priority", FromStatus = "P2", ToStatus = "P1" },
                        new JiraHistoryItemResponse { FieldId = id.Value, FromStatus = "No", ToStatus = "Yes" },
                        new JiraHistoryItemResponse { Field = "Link", From = oldLink, FromStatus = "This issue is tested by QA-1" },
                        new JiraHistoryItemResponse { Field = "Link", To = newLink, ToStatus = "This work item is tested by QA-2" }]
                }]
        };
        var executor = new Mock<IJiraSearchExecutor>(MockBehavior.Strict);
        executor.Setup(e => e.SearchIssuesAsync(It.IsAny<JqlQuery>(), It.IsAny<JiraSearchFields>(), CancellationToken.None))
            .ReturnsAsync([issue]);
        executor.Setup(e => e.GetIssueChangelogsAsync(It.IsAny<IReadOnlyList<IssueKey>>(),
                It.Is<IReadOnlyList<string>>(fields => fields.Count == 0), CancellationToken.None)).ReturnsAsync(histories);
        var resolver = new Mock<IJiraFieldResolver>();
        resolver.Setup(r => r.TryResolveFieldIdAsync(marker, CancellationToken.None)).ReturnsAsync(id);
        var jql = new JiraJqlFacade(new TeamTasksJqlBuilder(settings), new ReleaseIssuesJqlBuilder(settings),
            new ArchTasksJqlBuilder(settings), new GlobalIncidentsJqlBuilder(settings));
        var client = new JiraIssueSearchClient(executor.Object, jql, resolver.Object, settings, DecemberRun());

        var items = await client.GetIssuesMovedToDoneThisMonthAsync(settings.Value.ProjectKey, new StatusName("Done"),
            [], CancellationToken.None, marker, includeIssueLinks: true);
        var created = await client.GetIssuesCreatedThisMonthAsync(settings.Value.ProjectKey, [], CancellationToken.None, marker);

        var bug = items.Should().ContainSingle().Which;
        bug.Priority.Should().Be("P2");
        bug.ReporducedOnProd.Should().BeFalse();
        bug.IssueLinks.Should().Equal(new IssueLinkItem(new IssueKey("QA-1"), "is tested by"));
        created.Should().ContainSingle().Which.Priority.Should().Be("P2");
    }

    [Theory]
    [InlineData("2026-10-31T23:30:00Z", 11, 1)]
    [InlineData("2026-11-30T23:00:00Z", 12, 1)]
    [InlineData("2026-11-30", 11, 30)]
    public void ReleaseDatesUseTheJiraCalendar(string value, int month, int day)
    {
        var context = new ReleaseIssueMappingContext(new JiraFieldId("released"), new JiraFieldName("Released"),
            null, null, [], null, new JiraFieldName("Rollback"), null, null)
        {
            CalendarTimeZone = DecemberRun().JiraTimeZone
        };
        var row = new JiraIssueKeyResponse
        {
            Key = "REL-1",
            Fields = new JiraIssueFieldsResponse
            {
                AdditionalFields = new Dictionary<string, JsonElement> { ["released"] = JsonSerializer.SerializeToElement(value) }
            }
        };

        ReleaseIssueMapper.MapIssues([row], context).Should().ContainSingle()
            .Which.ReleaseDate.Should().Be(new DateOnly(2026, month, day));
    }

    [Fact]
    public void ReleaseMappingSkipsUnreadableDatesAndUsesDisplayNameWhenFieldIdIsAbsent()
    {
        var context = new ReleaseIssueMappingContext(new JiraFieldId("released"), new JiraFieldName("Released"),
            null, null, [], null, new JiraFieldName("Rollback"), null, null)
        {
            CalendarTimeZone = DecemberRun().JiraTimeZone
        };
        var inputs = new object?[] { null, false, " ", "unknown", "2026-11-30T23:00:00Z" };
        var rows = inputs.Select((value, index) => new JiraIssueKeyResponse
        {
            Key = $"REL-{index + 1}",
            Fields = new JiraIssueFieldsResponse
            {
                AdditionalFields = new Dictionary<string, JsonElement>
                {
                    ["Released"] = JsonSerializer.SerializeToElement(value)
                }
            }
        }).ToList();
        rows.Add(new JiraIssueKeyResponse { Key = "REL-6" });
        rows.Add(new JiraIssueKeyResponse { Key = "REL-7", Fields = new JiraIssueFieldsResponse() });
        rows.Add(new JiraIssueKeyResponse
        {
            Key = "REL-8",
            Fields = new JiraIssueFieldsResponse
            {
                AdditionalFields = new Dictionary<string, JsonElement>
                {
                    ["Other"] = JsonSerializer.SerializeToElement("2026-11-30")
                }
            }
        });

        var release = ReleaseIssueMapper.MapIssues(rows, context).Should().ContainSingle().Which;

        release.Key.Should().Be(new IssueKey("REL-5"));
        release.ReleaseDate.Should().Be(new DateOnly(2026, 12, 1));
    }

    [Fact]
    public void NovemberIncidentsUsePrimaryStartAndExcludeDecemberRecovery()
    {
        var run = DecemberRun();
        var primary = new ResolvedJiraField(new JiraFieldName("Start"), new JiraFieldId("start"));
        var fallback = new ResolvedJiraField(new JiraFieldName("Fallback"), new JiraFieldId("fallback"));
        var recovery = new ResolvedJiraField(new JiraFieldName("Recovery"), new JiraFieldId("recovery"));
        var context = new GlobalIncidentMappingContext([primary, fallback], [recovery], null,
            new JiraFieldName("Impact"), null, new JiraFieldName("Urgency"), new Dictionary<JiraFieldName, JiraFieldId?>())
        {
            Window = run.GetWindow(ReportPeriod.FromMonthLabel(new MonthLabel("2026-11"))),
            CalendarTimeZone = run.JiraTimeZone
        };

        var incidents = GlobalIncidentMapper.MapIssues([
            Incident("AAA-1", "2026-11-30T23:00:00Z", "2026-11-20", null),
            Incident("AAA-2", null, "2026-11-01", "2026-11-30T23:00:00Z")], context);

        var open = incidents.Should().ContainSingle().Which;
        open.Key.Value.Should().Be("AAA-2");
        open.IncidentStartUtc.Should().Be(new DateTimeOffset(2026, 10, 31, 23, 0, 0, TimeSpan.Zero));
        open.IncidentRecoveryUtc.Should().BeNull();
        open.Duration.Should().BeNull();
    }

    [Theory]
    [InlineData("2026-03-27T22:30:00Z", "2026-03-29T22:30:00Z", 1)]
    [InlineData("2026-10-23T21:30:00Z", "2026-10-25T23:30:00Z", 1)]
    public void TimelineExcludesWeekendInJiraTimeAcrossOffsetChanges(string created, string completed, int hours)
    {
        var settings = JiraIssueSearchClientBehaviorTests.CreateSettings(excludeWeekend: true, monthLabel: "2026-11");
        var mapper = new IssueTimelineMapper(new TransitionBuilder(settings), settings, DecemberRun());
        var response = new JiraIssueResponse
        {
            Fields = new JiraIssueFieldsResponse { Created = created },
            Changelog = new JiraChangelogResponse { Histories = [Change(completed, "Open", "Done")] }
        };

        mapper.Map(response, new IssueKey("APP-1")).Transitions.Should().ContainSingle()
            .Which.SincePrevious.Should().Be(TimeSpan.FromHours(hours));
    }

    [Theory]
    [InlineData(2026, 3, 8, 5)]
    [InlineData(2026, 11, 1, 4)]
    public void WindowStartsAtFirstValidInstantWhenMidnightIsSkippedOrRepeated(int year, int month, int day, int utcHour)
    {
        var run = DecemberRun() with { JiraTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Havana") };
        var date = new DateOnly(year, month, day);
        var window = run.GetWindow(ReportPeriod.FromDateRange(date, date));
        var firstInstant = new DateTimeOffset(year, month, day, utcHour, 0, 0, TimeSpan.Zero);

        window.Includes(firstInstant).Should().BeTrue();
        window.Includes(firstInstant.AddTicks(-1)).Should().BeFalse();
    }

    [Theory]
    [InlineData("QA-1", null)]
    [InlineData("QA-1", "This issue is tested by QA-2")]
    [InlineData("123", "This issue is tested by another issue")]
    public void IncompleteLinkHistoryReportsAnUnavailableHistoricalResult(string reference, string? description)
    {
        var row = new IssueListItem(new IssueKey("APP-1"), new IssueSummary("Example"));
        var run = DecemberRun();
        var window = run.GetWindow(ReportPeriod.FromMonthLabel(new MonthLabel("2026-11")));
        var context = new IssueListMappingContext(null, null, IncludeIssueLinks: true);
        var change = new JiraHistoryResponse
        {
            Created = "2026-12-01T10:00:00Z",
            Items = [new JiraHistoryItemResponse { Field = "Link", To = reference, ToStatus = description }]
        };

        var restore = () => JiraHistoricalIssueDetails.Restore(row, [change], context, window);

        restore.Should().Throw<JiraMappingException>();
    }

    private static JiraIssueKeyResponse Incident(string key, string? start, string? fallback, string? recovery) => new()
    {
        Key = key,
        Fields = new JiraIssueFieldsResponse
        {
            AdditionalFields = new Dictionary<string, JsonElement>
            {
                ["start"] = JsonSerializer.SerializeToElement(start),
                ["fallback"] = JsonSerializer.SerializeToElement(fallback),
                ["recovery"] = JsonSerializer.SerializeToElement(recovery)
            }
        }
    };

    internal static ReportRunContext DecemberRun() => new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero))
    {
        JiraTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Malta")
    };

    private static JiraIssueKeyResponse Issue(string id, string created) => new()
    {
        Id = id,
        Key = "AAA-" + id,
        Fields = new JiraIssueFieldsResponse
        {
            Created = created,
            Updated = "2026-12-06T00:00:00Z",
            Status = new JiraIssueStatusResponse { Name = "Open" }
        }
    };

    private static JiraHistoryResponse Change(string at, string from, string to) => new()
    {
        Created = at,
        Items = [new JiraHistoryItemResponse { Field = "status", FromStatus = from, ToStatus = to }]
    };
}
