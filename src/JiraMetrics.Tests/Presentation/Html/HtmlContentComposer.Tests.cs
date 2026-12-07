using System.Text.RegularExpressions;
using System.Xml.Linq;

using FluentAssertions;

using JiraMetrics.Models;
using JiraMetrics.Models.Configuration;
using JiraMetrics.Models.ValueObjects;
using JiraMetrics.Presentation.Html;

namespace JiraMetrics.Tests.Presentation.Html;

public sealed partial class HtmlContentComposerTests
{
    [Fact(DisplayName = "Compose renders injected sections in configured order")]
    [Trait("Category", "Unit")]
    public void ComposeWithInjectedSectionsPreservesTheirOrder()
    {
        // Arrange
        var composer = new HtmlContentComposer(
        [
            new StubHtmlSection("<section id=\"first\"></section>"),
            new StubHtmlSection("<section id=\"second\"></section>")
        ]);
        var reportData = new JiraReportData
        {
            RunContext = CreateRunContext(),
            Settings = CreateSettings(),
            Source = new JiraReportSourceData(),
            Transitions = new JiraReportTransitionData()
        };

        // Act
        var html = composer.Compose(reportData);

        // Assert
        html.IndexOf("id=\"first\"", StringComparison.Ordinal).Should()
            .BeLessThan(html.IndexOf("id=\"second\"", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Compose renders interactive Jira report sections")]
    [Trait("Category", "Unit")]
    public void ComposeWhenDataExistsRendersExpectedSectionsAndControls()
    {
        // Arrange
        var composer = new HtmlContentComposer();
        var reportData = CreateReportData();

        // Act
        var html = composer.Compose(reportData);

        // Assert
        html.Should().Contain("JiraFlowInspector HTML Report");
        html.Should().Contain("2026-02-03 23:59:58 +02:00");
        html.Should().Contain("report-nav");
        html.Should().Contain("href=\"#path-groups\"");
        html.Should().Contain("<a href=\"#qa-short-summary\">QA Short Summary</a>");
        html.Should().Contain("<div class=\"report-nav-group\" data-nav-group=\"qa\">");
        html.Should().Contain("class=\"report-nav-parent\" href=\"#qa-summary\">QA Snapshot</a>");
        html.Should().Contain("<div class=\"report-nav-children\" aria-label=\"QA Snapshot subsections\">");
        foreach (var qaChildSectionId in new[]
                 {
                     "bug-open-issues",
                     "bug-done-issues",
                     "bug-rejected-issues",
                     "qa-pickup-summary",
                     "qa-pickup-75",
                     "qa-testing-issues",
                     "qa-testing-75",
                     "qa-hold-summary",
                     "qa-hold-issues",
                     "qa-hold-75",
                     "test-coverage"
                 })
        {
            html.Should().Contain($"class=\"report-nav-child\" href=\"#{qaChildSectionId}\"");
        }

        html.Should().Contain("<div class=\"report-nav-group\" data-nav-group=\"release\">");
        html.Should().Contain("class=\"report-nav-parent\" href=\"#releases\">Release Report</a>");
        html.Should().Contain("<div class=\"report-nav-children\" aria-label=\"Release Report subsections\">");
        html.Should().Contain(
            "class=\"report-nav-child\" href=\"#components-release-table\">Components Release Table</a>");
        html.Should().Contain("<div class=\"report-nav-group\" data-nav-group=\"finished-tasks\">");
        html.Should().Contain("class=\"report-nav-parent\" href=\"#finished-tasks\">Finished Tasks</a>");
        html.Should().Contain("<div class=\"report-nav-children\" aria-label=\"Finished Tasks subsections\">");
        foreach (var finishedTasksChildSectionId in new[]
                 {
                     "done-issues",
                     "done-duration-75",
                     "rejected-issues",
                     "path-summary",
                     "path-groups"
                 })
        {
            html.Should().Contain(
                $"class=\"report-nav-child\" href=\"#{finishedTasksChildSectionId}\"");
        }

        var navigationStart = html.IndexOf("<aside class=\"report-nav\"", StringComparison.Ordinal);
        var navigationEnd = html.IndexOf("</aside>", navigationStart, StringComparison.Ordinal);
        var navigationHtml = html[navigationStart..navigationEnd];
        var navigationSectionIds = NavigationLinkRegex().Matches(navigationHtml)
            .Select(match => match.Groups["id"].Value);
        var shortDetailsStart = html.IndexOf("<div id=\"short-report-details\">", StringComparison.Ordinal);
        var contentSectionIds = ContentSectionRegex().Matches(html[..shortDetailsStart])
            .Select(match => match.Groups["id"].Value);
        navigationSectionIds.Should().Equal(contentSectionIds);

        html.Should().Contain("Issues moved to Done in selected period");
        html.Should().Contain("Path Groups Summary");
        html.Should().Contain("Transition Len");
        html.Should().Contain("data-toggle-detail");
        html.Should().Contain("3h (3h)");
        html.Should().Contain("Release Report");
        html.Should().Contain("Components Release Table");
        html.Should().Contain("Bug Ratio: Open Issues");
        html.Should().Contain("href=\"#test-coverage\"");
        html.Should().Contain("Automated Test Coverage");
        html.Should().Contain("50%");
        html.Should().Contain("QA Snapshot");
        html.Should().NotContain("QA Transition Analysis");
        html.Should().Contain(">QA IN PROGRESS</h2>");
        html.Should().Contain(">QA IN PROGRESS 75P per type</h2>");
        html.Should().NotContain(">QA Pickup</h2>");
        html.Should().Contain("QA On Hold Issues");
        html.Should().Contain("QA In Progress Issues");
        html.Should().Contain("AQA Coverage");
        html.Should().Contain("1/2 (50%)");
        html.Should().Contain("Testing time by issue");
        html.Should().Contain("1 (P1: 1, P2: 0, P3: 0, P4: 0)");
        html.Should().Contain("1 (P1: 0, P2: 0, P3: 0, P4: 1)");
        html.Should().Contain("0.13 days");
        html.Should().Contain("General Statistics");
        html.Should().Contain("General Statistics is a current snapshot.");
        html.Should().Contain("It is not a historical period slice.");
        html.Should().Contain("Unresolved 30+ Days Tasks is a current snapshot.");
        html.Should().Contain("Long-running task");
        html.Should().Contain("Issue Type");
        html.Should().Contain("Ada Lovelace");
        html.Should().Contain("In Progress");
        html.Should().Contain("Architecture Tasks");
        html.Should().Contain("Global Incidents");
        html.Should().Contain("Failed Issues");
        html.Should().Contain("Roadmap is a current snapshot.");
        html.Should().Contain("It is not built from historical data");
        html.Should().Contain("Platform Growth");
        html.Should().Contain("data-filter-operator=\"min\"");
        html.Should().Contain("data-filter-operator=\"max\"");
        html.Should().Contain("data-multi-select");
        html.Should().Contain("data-multi-select-label>Status</span>");
        html.Should().Contain("data-multi-select-label>Roadmap</span>");
        html.Should().Contain("data-table-panel");
        html.Should().Contain("data-sort-column=\"0\"");
        html.Should().Contain("Reset Filters");
        html.Should().Contain("browse/AAA-1");
        AssertMarkersAppearInOrder(
            html,
            "id=\"global-incidents\"",
            "id=\"ratios\"",
            "id=\"qa-short-summary\"",
            "id=\"qa-summary\"",
            "id=\"qa-pickup-summary\"",
            "id=\"qa-pickup-75\"",
            "id=\"qa-testing-issues\"",
            "id=\"qa-testing-75\"",
            "id=\"qa-hold-summary\"",
            "id=\"qa-hold-issues\"",
            "id=\"qa-hold-75\"",
            "id=\"bug-open-issues\"",
            "id=\"bug-done-issues\"",
            "id=\"bug-rejected-issues\"",
            "id=\"test-coverage\"",
            "id=\"finished-tasks\"",
            "id=\"done-issues\"",
            "id=\"done-duration-75\"",
            "id=\"rejected-issues\"",
            "id=\"path-summary\"",
            "id=\"path-groups\"",
            "id=\"releases\"",
            "id=\"components-release-table\"",
            "id=\"arch-tasks\"",
            "id=\"general-statistics\"",
            "id=\"unresolved-30-days-tasks\"",
            "id=\"failures\"",
            "id=\"roadmap\"");
        html.IndexOf("id=\"global-incidents\"", StringComparison.Ordinal).Should()
            .BeLessThan(html.IndexOf("id=\"ratios\"", StringComparison.Ordinal));
        html.IndexOf("id=\"qa-summary\"", StringComparison.Ordinal).Should()
            .BeLessThan(html.IndexOf("id=\"bug-open-issues\"", StringComparison.Ordinal));
        html.IndexOf("id=\"bug-rejected-issues\"", StringComparison.Ordinal).Should()
            .BeLessThan(html.IndexOf("id=\"test-coverage\"", StringComparison.Ordinal));
        var finishedTasksStart = html.IndexOf("id=\"finished-tasks\"", StringComparison.Ordinal);
        var finishedTasksEnd = html.IndexOf("id=\"done-issues\"", finishedTasksStart, StringComparison.Ordinal);
        var finishedTasks = html[finishedTasksStart..finishedTasksEnd];
        AssertMarkersAppearInOrder(
            finishedTasks,
            "Finished Tasks",
            "Moved to Done",
            "Moved to Rejected");
        finishedTasks.Should().NotContain("Issue Types with 75P");
        finishedTasks.Should().NotContain("Issues in 75P Sample");
        finishedTasks.Should().NotContain("Successful Path Analyses");
        finishedTasks.Should().NotContain("Matched Stage");
        finishedTasks.Should().NotContain("Failed Path Analyses");
        finishedTasks.Should().NotContain("Path Groups");
        finishedTasks.Should().Contain("data-default-sort-column=\"\"");
        var qaSummaryStart = html.IndexOf("id=\"qa-summary\"", StringComparison.Ordinal);
        var qaSummaryEnd = html.IndexOf("id=\"qa-pickup-summary\"", qaSummaryStart, StringComparison.Ordinal);
        var qaSummary = html[qaSummaryStart..qaSummaryEnd];
        qaSummary.Should().Contain("data-default-sort-column=\"\"");
        AssertMarkersAppearInOrder(
            qaSummary,
            "QA Hold 75P",
            "QA On Hold Issues",
            "QA In Progress 75P",
            "QA In Progress Issues",
            "QA In Progress Coverage",
            "AQA Coverage",
            "Total Done Code Tasks",
            "Total Rejected Code Tasks",
            "Total Finished Tasks");
        html.IndexOf("id=\"general-statistics\"", StringComparison.Ordinal).Should()
            .BeLessThan(html.IndexOf("id=\"unresolved-30-days-tasks\"", StringComparison.Ordinal));
        html.IndexOf("id=\"unresolved-30-days-tasks\"", StringComparison.Ordinal).Should()
            .BeLessThan(html.IndexOf("id=\"failures\"", StringComparison.Ordinal));
        html.IndexOf("id=\"failures\"", StringComparison.Ordinal).Should()
            .BeLessThan(html.IndexOf("id=\"roadmap\"", StringComparison.Ordinal));
        var unresolvedSectionStart = html.IndexOf(
            "id=\"unresolved-30-days-tasks\"",
            StringComparison.Ordinal);
        var unresolvedSectionEnd = html.IndexOf(
            "id=\"failures\"",
            unresolvedSectionStart,
            StringComparison.Ordinal);
        var unresolvedSection = html[unresolvedSectionStart..unresolvedSectionEnd];
        unresolvedSection.Should().Contain("data-default-sort-column=\"2\" data-default-sort-direction=\"asc\"");
        unresolvedSection.Should().Contain("data-multi-select-label>Issue Type</span>");
        unresolvedSection.Should().Contain("data-multi-select-label>Status</span>");
    }

    [Fact(DisplayName = "QA short summary uses period totals, QA samples and test coverage")]
    [Trait("Category", "Unit")]
    public void ShortSummaryShowsFieldsFromTheirRespectiveSnapshots()
    {
        var html = new HtmlQaShortSummarySection().Compose(CreateReportData());
        var fields = XElement.Parse(html).Descendants("dt").ToDictionary(
            label => label.Value, label => label.ElementsAfterSelf().Single().Value);

        fields.Should().HaveCount(38);
        fields["Done Tasks (Period)"].Should().Be("2");
        fields["Rejected Tasks (Period)"].Should().Be("1");
        fields["Open Bugs (All Envs)"].Should().Be("1");
        fields["Open Production Bugs P1"].Should().Be("1");
        fields["Done Bugs P4 (All Envs)"].Should().Be("1");
        fields["Done Production Bugs P4"].Should().Be("0");
        fields["Rejected Bugs (All Envs)"].Should().Be("0");
        fields["QA In Progress Tasks"].Should().Be("1");
        fields["QA Coverage Total Tasks"].Should().Be("1");
        fields["QA On Hold Tasks"].Should().Be("1");
        fields["QA On Hold p75 Days"].Should().Be("5.74");
        fields["Total QA p75 Days"].Should().Be("7");
        fields["QA In Progress p75 Days"].Should().Be("0.13");
        fields["Autotest-Covered Tasks"].Should().Be("1");
        fields["Autotest Coverage Total Tasks"].Should().Be("2");
    }

    [Fact(DisplayName = "QA short summary distinguishes unavailable data from zero")]
    [Trait("Category", "Unit")]
    public void ShortSummaryPreservesAvailableFieldsWhenOptionalLoadsFail()
    {
        var report = CreateReportData([
            new(OptionalReportSection.BugRatio, new ErrorMessage("Bug data unavailable")),
            new(OptionalReportSection.TestCoverage, new ErrorMessage("Coverage unavailable"))
        ]);
        var html = new HtmlQaShortSummarySection().Compose(report);

        html.Should().Contain("<dt>Open Production Bugs P1</dt><dd>N/A</dd>");
        html.Should().Contain("<dt>Autotest-Covered Tasks</dt><dd>N/A</dd>");
        html.Should().Contain("<dt>QA In Progress Tasks</dt><dd>1</dd>");
    }

    [Fact(DisplayName = "Compose renders empty-state text when report has no data")]
    [Trait("Category", "Unit")]
    public void ComposeWhenDataIsEmptyRendersEmptyStates()
    {
        // Arrange
        var composer = new HtmlContentComposer();
        var settings = CreateSettings();
        var reportData = new JiraReportData
        {
            RunContext = CreateRunContext(),
            Settings = settings,
            Source = new JiraReportSourceData(),
            Transitions = new JiraReportTransitionData()
        };

        // Act
        var html = composer.Compose(reportData);

        // Assert
        html.Should().Contain("No issues.");
        html.Should().Contain("No path groups.");
        html.Should().Contain("No task totals available.");
        html.Should().Contain("<dt>QA On Hold p75 Days</dt><dd>N/A</dd>");
        html.Should().NotContain("id=\"failures\"");
    }

    [Fact(DisplayName = "Short report selects the largest group and only Created and Done totals")]
    [Trait("Category", "Unit")]
    public void ShortReportUsesGroupSizeAndPeriodCounters()
    {
        var source = CreateReportData();
        var largest = source.Transitions.PathGroups.Single();
        var smaller = PathGroup.Create(new PathLabel("Other route"), [],
            [new PercentileTransition(new("Other"), new("Done"), TimeSpan.FromDays(10))]);
        var data = new JiraReportData
        {
            RunContext = source.RunContext,
            Settings = source.Settings,
            Ratios = source.Ratios,
            Transitions = new JiraReportTransitionData { PathGroups = [smaller, largest] }
        };
        var bars = HtmlPathGroupsSection.BuildLargestGroupTransitions(data);
        bars.Should().Contain("Open -> Done").And.Contain("3h (3h)")
            .And.NotContain("Other").And.NotContain("<h3>Tasks</h3>");

        var table = HtmlRatiosSection.BuildShortTaskTotals(data);
        var start = table.IndexOf("<tbody>", StringComparison.Ordinal);
        var end = table.IndexOf("</tbody>", start, StringComparison.Ordinal);
        var rows = XElement.Parse(table[start..end] + "</tbody>").Elements("tr");
        rows.Select(row => string.Join(" = ", row.Elements("td").Select(cell => cell.Value)))
            .Should().Equal("All tasks: Created = 4", "All tasks: Done = 2");
    }

    [Fact(DisplayName = "Compose renders optional section failures and omits unavailable data sections")]
    [Trait("Category", "Unit")]
    public void ComposeWhenOptionalSectionFailsRendersWarningInsteadOfEmptySection()
    {
        // Arrange
        var composer = new HtmlContentComposer();
        var reportData = CreateReportData(
        [
            new OptionalSectionLoadFailure(
                OptionalReportSection.ReleaseReport,
                new ErrorMessage("Release data unavailable."))
        ]);

        // Act
        var html = composer.Compose(reportData);

        // Assert
        html.Should().Contain("Optional Sections Unavailable");
        html.Should().Contain("Release data unavailable.");
        html.Should().NotContain("id=\"releases\"");
        html.Should().NotContain("id=\"components-release-table\"");
    }

    private static JiraReportData CreateReportData(
        IReadOnlyList<OptionalSectionLoadFailure>? optionalSectionFailures = null)
    {
        var settings = CreateSettings();
        var transition = new TransitionEvent(
            new StatusName("Open"),
            new StatusName("Done"),
            new DateTimeOffset(2026, 2, 10, 12, 0, 0, TimeSpan.Zero),
            TimeSpan.FromHours(3));
        var issue = new IssueTimeline(
            new IssueKey("AAA-1"),
            new IssueTypeName("Task"),
            new IssueSummary("Task summary"),
            new DateTimeOffset(2026, 2, 9, 10, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 2, 10, 12, 0, 0, TimeSpan.Zero),
            [transition],
            PathKey.FromTransitions([transition]),
            PathLabel.FromTransitions([transition]),
            subItemsCount: 2,
            hasPullRequest: true);

        return new JiraReportData
        {
            RunContext = CreateRunContext(),
            Settings = settings,
            Source = new JiraReportSourceData
            {
                SearchIssueCount = new ItemCount(1),
                ReleaseIssues =
                [
                    new ReleaseIssueItem(
                        new IssueKey("RLS-1"),
                        new IssueSummary("Release title"),
                        new DateOnly(2026, 2, 10),
                        tasks: 3,
                        components: 1,
                        componentNames: ["Trading"],
                        environmentNames: ["P005"])
                ],
                ArchTasks =
                [
                    new ArchTaskItem(
                        new IssueKey("AAA-7"),
                        new IssueSummary("Architecture review"),
                        new DateTimeOffset(2026, 2, 2, 9, 30, 0, TimeSpan.Zero))
                ],
                Unresolved30DaysTasks =
                [
                    new IssueListItem(
                        new IssueKey("AAA-30"),
                        new IssueSummary("Long-running task"),
                        new DateTimeOffset(2025, 12, 1, 9, 0, 0, TimeSpan.Zero),
                        issueType: "Story",
                        assignee: "Ada Lovelace",
                        status: "In Progress")
                ],
                RoadmapItems =
                [
                    new RoadmapItem(
                        new IssueKey("PLAN-1"),
                        new IssueSummary("Platform Growth"),
                        "In Progress",
                        "Committed",
                        new DateOnly(2026, 2, 1),
                        new DateOnly(2026, 4, 30))
                ],
                GlobalIncidents =
                [
                    new GlobalIncidentItem(
                        new IssueKey("INC-1"),
                        new IssueSummary("ADF disabled"),
                        new DateTimeOffset(2026, 2, 12, 10, 0, 0, TimeSpan.Zero),
                        new DateTimeOffset(2026, 2, 12, 10, 49, 0, TimeSpan.Zero),
                        impact: "High",
                        urgency: "Major")
                ],
                OpenIssuesByStatus =
                [
                    new StatusIssueTypeSummary(
                        new StatusName("In Progress"),
                        new ItemCount(1),
                        [new IssueTypeCountSummary(new IssueTypeName("Task"), new ItemCount(1))])
                ]
            },
            Ratios = new JiraReportRatioData
            {
                AllTasks = new IssueRatioSnapshot(
                    new ItemCount(4),
                    new ItemCount(1),
                    new ItemCount(2),
                    new ItemCount(1),
                    new ItemCount(3),
                    [],
                    [],
                    []),
                Bugs = new IssueRatioSnapshot(
                    new ItemCount(2),
                    new ItemCount(1),
                    new ItemCount(1),
                    new ItemCount(0),
                    new ItemCount(1),
                    [
                        new IssueListItem(
                            new IssueKey("AAA-2"),
                            new IssueSummary("Open prod bug"),
                            new DateTimeOffset(2026, 2, 8, 10, 0, 0, TimeSpan.Zero),
                            reporducedOnProd: true,
                            priority: "P1")
                    ],
                    [
                        new IssueListItem(
                            new IssueKey("AAA-3"),
                            new IssueSummary("Done bug"),
                            new DateTimeOffset(2026, 2, 7, 10, 0, 0, TimeSpan.Zero),
                            priority: "P4")
                    ],
                    []),
                TestCoverage = new TestCoverageSnapshot(
                [
                    new IssueListItem(new IssueKey("AAA-10"), new IssueSummary("Covered supertask")),
                    new IssueListItem(new IssueKey("AAA-11"), new IssueSummary("Uncovered supertask"))
                ],
                [
                    new IssueListItem(new IssueKey("AAA-10"), new IssueSummary("Covered supertask"))
                ])
            },
            Transitions = new JiraReportTransitionData
            {
                DoneIssues = [issue],
                DoneDaysAtWork75PerType =
            [
                new IssueTypeWorkDays75Summary(new IssueTypeName("Task"), new ItemCount(1), TimeSpan.FromHours(3))
            ],
                QaTransitionAnalysis = new QaTransitionAnalysis(
                new ItemCount(1),
                [
                    new TransitionMeasurementIssue(
                        issue,
                        new TransitionMeasurementRule(new StatusName("Open"), new StatusName("Done")),
                        transition.At,
                        transition.SincePrevious)
                ],
                TimeSpan.FromHours(3),
                [new IssueTypeDuration75Summary(new IssueTypeName("Task"), new ItemCount(1), TimeSpan.FromHours(3))],
                [
                    new TransitionMeasurementIssue(
                        issue,
                        new TransitionMeasurementRule(new StatusName("Open"), new StatusName("Done")),
                        transition.At,
                        transition.SincePrevious)
                ],
                TimeSpan.FromDays(7),
                [new IssueTypeDuration75Summary(new IssueTypeName("Task"), new ItemCount(1), TimeSpan.FromDays(7))],
                [
                    new TransitionMeasurementIssue(
                        issue,
                        new TransitionMeasurementRule(new StatusName("QA on hold"), new StatusName("QA IN PROGRESS")),
                        transition.At,
                        transition.SincePrevious)
                ],
                TimeSpan.FromDays(5.74),
                [new IssueTypeDuration75Summary(new IssueTypeName("Task"), new ItemCount(1), TimeSpan.FromDays(5.74))]),
                PathSummary = new PathGroupsSummary(
                new ItemCount(1),
                new ItemCount(1),
                new ItemCount(1),
                new ItemCount(1)),
                PathGroups =
            [
                new PathGroup(
                    issue.PathLabel,
                    [issue],
                    [new PercentileTransition(new StatusName("Open"), new StatusName("Done"), TimeSpan.FromHours(3))],
                    TimeSpan.FromHours(3))
            ]
            },
            Failures = [new LoadFailure(new IssueKey("AAA-9"), new ErrorMessage("Timeout"))],
            OptionalSectionFailures = optionalSectionFailures ?? []
        };
    }

    private static AppSettings CreateSettings() =>
        new(
            new JiraBaseUrl("https://example.atlassian.net"),
            new JiraEmail("user@example.com"),
            new JiraApiToken("token"),
            new ProjectKey("AAA"),
            new StatusName("Done"),
            new StatusName("Reject"),
            [new StageName("Code Review")],
            new MonthLabel("2026-02"),
            testCoverage: new TestCoverageSettings(
                issueTypes: [new IssueTypeName("SuperTask")],
                testProjectKey: new ProjectKey("QA"),
                linkName: "is tested by"),
            releaseReport: new ReleaseReportSettings(
                new ProjectKey("RLS"),
                "ADF",
                "Release date",
                componentsFieldName: "Components"),
            archTasksReport: new ArchTasksReportSettings("project = AAA"),
            unresolved30DaysTasksReport: new Unresolved30DaysTasksReportSettings(
                "project = AAA AND statusCategory != Done AND created <= -30d ORDER BY created ASC"),
            globalIncidentsReport: new GlobalIncidentsReportSettings(jqlFilter: "labels = INCIDENT"),
            roadmapReport: new RoadmapReportSettings(
                "project = PROJECT_KEY AND issuetype = IDEA_TYPE",
                "Roadmap[Dropdown]"));

    private static ReportRunContext CreateRunContext() =>
        new(new DateTimeOffset(2026, 2, 3, 23, 59, 58, TimeSpan.FromHours(2)));

    private static void AssertMarkersAppearInOrder(string content, params string[] markers)
    {
        var previousIndex = -1;
        foreach (var marker in markers)
        {
            var markerIndex = content.IndexOf(marker, previousIndex + 1, StringComparison.Ordinal);
            markerIndex.Should().BeGreaterThan(
                previousIndex,
                $"'{marker}' should appear after the preceding report section");
            previousIndex = markerIndex;
        }
    }

    [GeneratedRegex("href=\"#(?<id>[^\"]+)\"")]
    private static partial Regex NavigationLinkRegex();

    [GeneratedRegex("<section class=\"[^\"]*table-section[^\"]*\" id=\"(?<id>[^\"]+)\"")]
    private static partial Regex ContentSectionRegex();

    private sealed class StubHtmlSection(string html) : IHtmlReportSection
    {
        public string Compose(JiraReportData reportData) => html;
    }
}
