# JiraFlowInspector

<img src="FlowLogo.png" alt="logo" width="250">

JiraFlowInspector is a console analytics utility for Jira workflows.
It analyzes how issues move across statuses, highlights bug/release metrics, and can export reports to PDF and HTML.

## Features

- Jira Cloud authentication with `Email` + `ApiToken`.
- Transition analytics for issues moved to `Done` in a selected month or explicit date range.
- Optional custom transition analysis for a configured `FromStatusName -> ToStatusName` transition.
- Optional reject flow support (`RejectStatusName`).
- Optional bug ratio report with open/done/rejected/finished metrics.
- Optional automated test coverage percentage for completed tasks linked to test-project tasks.
- Optional release report by label, custom release date field, and optional environment filter.
- Optional architecture tasks report driven by custom JQL or JQL template.
- Optional unresolved 30+ days tasks snapshot driven by custom JQL.
- Optional current roadmap snapshot with status, roadmap value, and start/end dates.
- Optional global incidents report by namespace/project and JQL filter.
- Optional internal incidents breakdown by configured issue types.
- Optional current open-issue statistics grouped by status and issue type.
- P75 transition timing per path group.
- Timeline diagrams in console and PDF, plus transition duration bars in HTML path-group details.
- Optional exclusion of weekends and specific calendar days from duration calculation.
- Optional hours-only display for duration and work-time metrics.
- Optional custom field filter (for team-level filtering).
- Optional retry policy for transient Jira API failures.
- Optional PDF export (QuestPDF), including clickable Jira links.
- Optional standalone HTML export with interactive filtering, sorting, quick section navigation, and clickable Jira links.

## What The App Does

1. Prints the running build version, then loads and validates the `Jira` settings.
2. Authenticates with Jira.
3. Resolves reporting period from either `MonthLabel` or explicit `From`/`To` dates.
   If none are configured, current UTC month is used.
4. Loads keys for issues that:
   `status CHANGED TO "<DoneStatusName>"` in the selected report period
   and ended that period in the configured status.
5. Optionally loads keys for `RejectStatusName` with the same final-status rule.
6. In parallel, loads the all-task ratio and configured optional datasets: releases,
   architecture tasks, global incidents, bug ratio, internal incidents, automated test coverage,
   unresolved 30+ days tasks, general statistics, and roadmap.
7. Loads changelogs for selected Done/Rejected issues and builds transition timelines.
8. Applies issue-type and required-stage filters.
9. Shows the supported console sections.
10. Independently renders enabled HTML and PDF outputs; failure in one format does not prevent the other format from being attempted.
11. Optionally appends custom transition analysis to the end of the PDF report and can create a separate custom-transition PDF.

## Important Behavior Rules

- The reporting window includes the first day and excludes midnight at the start of the following period,
  in the authenticated Jira profile's time zone. For an ongoing period the observation time is report generation.
- Created counts use the creation timestamp. Done and Rejected count distinct issues whose last status change
  in the window ended in that status, including issues created before the window. Reopening after the window
  preserves that completion. Reopening within the window removes it unless the issue finishes again before the cutoff.
- For example, a November report counts creations from November 1 at local midnight through the last
  instant of November 30. A task created in October and completed in November counts toward November
  completions. A task created in November and completed in December contributes only to November creations.
  A task created on December 1 appears in the December cohort.
- Timeline paths, QA transitions and durations retain earlier work on included issues and stop at the cutoff.
  Bug priority, the production marker and automated-test links use Jira's field history.
  Reconstruction depends on the changelog visible to the authenticated user. Jira must return a recognized
  profile time zone. A missing or unknown zone stops the run before report queries begin.
- Project, team and issue-type filters, issue titles, PR indicators, subtask counts, release metadata and incident
  attributes use current Jira values. The report identifies these fields alongside the period.
- `CreatedAfter` applies to transition analytics key search only.
- Use either `MonthLabel` or `From` + `To` for the main report period, but not both at the same time.
- `CustomFieldName` + `CustomFieldValue` are applied only when both are provided.
- Required stages use case-insensitive substring matching against both transition `From` and `To` statuses.
- Path grouping for transition analytics is built only from issues with detected code activity (`HasPullRequest = true`).
- `CustomTransitionAnalysis.CodeOnly = true` limits the custom transition PDF section to issues with detected code activity.
- General statistics, unresolved 30+ days tasks, and roadmap are current snapshots at generation time,
  not historical slices of the selected report period.
- `Unresolved30DaysTasks.Jql` is used as-is; the application does not add the 30-day or unresolved clauses automatically.
- `Roadmap` is currently rendered in HTML only. Internal incidents are currently rendered in PDF only.

## Report Sections

### Console Output

- Report context:
  report period, optional created-after date.
- Release report (optional):
  all releases in the selected report period by `ProjectLabel`, with tasks/components/environment details.
- Architecture tasks report (optional):
  tasks loaded by configured JQL, with `Created At`, `Resolved At`, and `Days in work`.
  Open tasks use `Created At -> observation time`; resolved tasks use `Created At -> Resolved At`.
  Open items are highlighted in red in console and PDF.
- Global incidents report (optional):
  incidents in the selected report period by configured namespace/project and optional JQL filter.
- All tasks ratio:
  created/open/done/rejected/finished counts and finished/created rate for the selected period.
- Bug ratio (optional):
  open/done/rejected/finished counts and finished/created rate.
- Bug ratio details (optional):
  separate tables for Open, Done, Rejected issues.
- Automated test coverage (optional):
  percentage of completed configured task types that have the configured Jira link to a task in the configured test project.
- Transition analysis:
  done table, optional rejected table.
- Path group summary:
  successful, matched stage, failed, path groups, and filter note
  that only tasks with code artefacts are included.
- Path groups:
  path, issue list, timeline diagram, P75 transition table.
- Execution summary:
  total runtime, Jira HTTP request count, retry count, total response payload size,
  total Jira latency, and per-endpoint telemetry table.
- Failed issues table (when any request fails per issue).

All list tables include `#` index column.

The execution summary endpoint table includes:

- `Endpoint`:
  HTTP method and Jira REST path.
- `Requests`:
  number of calls sent to that endpoint.
- `Retries`:
  retry attempts triggered by transient-failure policy.
- `Payload`:
  total response size received from that endpoint.
- `Total`:
  cumulative latency across all calls to that endpoint.
- `Avg`:
  average latency per call.
- `Max`:
  slowest single-call latency.

### PDF Output

When `Jira:Pdf:Enabled` is `true`, PDF includes:

- Header (`Jira Analytics`, generation timestamp, project, done status, report period, optional created-after/custom-field filter).
- Release report (if configured).
- Architecture tasks report (if configured).
- Global incidents report (if configured).
- All tasks ratio, bug ratio/details (if configured), and optional internal incidents breakdown.
- QA Short Summary with period task totals, P1–P4 bug counts across all environments and on production,
  QA coverage and p75 durations in days, and automated test coverage counts.
- Automated test coverage (if configured).
- Transition analysis tables (Done and optional Rejected).
- QA Snapshot (when enabled; enabled with default transition rules if the section is omitted).
- Path groups summary.
- Path groups with timeline diagrams and P75 tables.
- General statistics (when enabled).
- Unresolved 30+ Days Tasks snapshot (if configured).
- Failed issues (if any).
- Custom transition analysis (if configured), rendered at the very end of the report.

Jira issue identifiers are clickable links throughout the applicable PDF tables.

### HTML Output

When `Jira:Html:Enabled` is `true`, a standalone HTML report is generated independently of PDF output.

HTML output includes:

- Sticky quick navigation that follows the rendered section order and groups related subsections under
  `QA Snapshot`, `Finished Tasks`, and `Release Report`.
- Interactive per-table search, column filters, and sorting.
- Global incidents as the first report section when configured.
- Task ratios.
- `QA Short Summary` has its own navigation entry and displays the same fields as the PDF in a responsive grid.
  Unavailable metrics show `N/A`. Counts of zero are shown as `0`.
- Select **Short Report** to show the QA summary, p75 transition bars for the path group with the most issues,
  and the period's **All tasks: Created** and **All tasks: Done** totals. Select it again to return to the full report.
- `QA Snapshot` summary with QA IN PROGRESS, QA hold, testing, bug, finished-task, and optional `AQA Coverage` metrics.
  Its navigation group contains QA IN PROGRESS and QA hold summaries, testing/hold issue tables,
  P75-by-type tables, bug ratio Open/Done/Rejected details, and optional automated test coverage.
  Bug ratio detail tables include `ReporducedOnProd` and priority columns when configured.
- `Finished Tasks` summary with unique Finished, Done, and Rejected counts.
  Its navigation group contains Done/Rejected transition tables, work-duration P75 by issue type,
  Path Groups Summary, and Path Groups.
- Path Groups use compact rows (`#`, `Issues`, `TTM 75P`, `Transition Len`) and expandable details.
  Expanded details show tasks and transition duration bars with duration labels plus hours in parentheses.
- `Release Report`, with the optional `Components Release Table` shown as its navigation subsection.
- Architecture tasks report.
- General statistics near the end of the report, preceded by a note that it is a current snapshot.
- Unresolved 30+ Days Tasks after general statistics, with issue type/status filters and oldest tasks first.
- Failed issues only when failed issue loads exist.
- Roadmap as the final section when configured, with status/roadmap filters and start/end date filters.

The HTML page is designed for large monitors and can expand wider on 4K/ultrawide screens.
Jira issue identifiers are clickable links in HTML tables.

## Metrics Logic

### Transition Analytics

- Source set:
  issues moved to `DoneStatusName` during the selected report period and in that status at the end of the period.
- If `RejectStatusName` configured:
  rejected source set is loaded similarly.
- Issue types are filtered after loading timelines.
- Required path stages are enforced after issue-type filtering.
- Path groups are built from filtered issues with code activity only.
- P75 is calculated per transition index within each path group. Durations are sorted and the
  75th percentile is interpolated between the samples at rank `(count - 1) * 0.75` (zero-based).

### Custom Transition Analysis

`TeamTasks.IssueTransitions.CustomTransitionAnalysis` enables an extra PDF-only section at the end of the report.

- Matching issues are taken from the already loaded Done and Rejected transition-analysis issue sets.
- A row is included when the issue changelog contains the configured `FromStatusName -> ToStatusName` status transition.
- If the same transition happened more than once, the latest matching transition is used.
- The duration column is named `Days for "FromStatusName -> ToStatusName"` or `Hours for ...` when `ShowTimeCalculationsInHoursOnly = true`.
- Rows are ordered by that duration from highest to lowest, then by issue key.
- The section includes a P75 table per issue type for the configured transition.
- If `CodeOnly = true`, only issues with detected code activity (`HasPullRequest = true`) are shown.
- If `GenerateSeparateReport = true`, a second PDF containing only the custom transition analysis is generated and opened automatically.
  Its filename uses the configured `Pdf.OutputPath` filename with `CustomTransition_` prefix and the same date suffix.

### Bug Ratio

`BugIssueNames` defines which issue types are treated as bugs.

- Open in the selected period:
  bug issues created in the selected period and not in the finished set.
- Done in the selected period:
  bug issues moved to `DoneStatusName` in the selected period and in done status at period end.
- Rejected in the selected period:
  bug issues moved to `RejectStatusName` in the selected period and in rejected status at period end.
- Finished in the selected period:
  union of Done and Rejected issue keys.
- Finished / Created:
  `finished / created * 100`.

### Automated Test Coverage

`TeamTasks.TestCoverage` enables coverage calculation for completed tasks linked to automated-test tasks.

Example generic values:

- `IssueTypes`: `["Testable Task"]`
- `TestProjectKey`: `TEST`
- `LinkName`: `is covered by`

Example:

```json
{
  "Jira": {
    "TeamTasks": {
      "TestCoverage": {
        "Enabled": true,
        "IssueTypes": [ "Testable Task" ],
        "TestProjectKey": "TEST",
        "LinkName": "is covered by"
      }
    }
  }
}
```

Calculation:

- Denominator:
  issues from `TeamTasks.ProjectKey` whose type is in `IssueTypes`, moved to `DoneStatusName` during the selected report period, and in `DoneStatusName` at period end.
- Numerator:
  denominator issues that have an issue link with relation text equal to `LinkName` and linked issue key from `TestProjectKey`.
- Coverage:
  `covered / denominator * 100`.

Later link additions and removals are reversed using Jira changelog entries. The mapper recognizes
the English prefixes `This issue` and `This work item` and reads the linked issue key from the
description. If the history cannot identify the previous relationship, the affected section reports
a loading failure.

### Internal Incidents

`TeamTasks.InternalIncidentIssueNames` reuses the same created/done/rejected period logic as task and bug ratios.
When configured, the PDF contains separate Open, Done, and Rejected issue lists for those issue types.
This is distinct from `GlobalIncidents`, which queries a separate Jira namespace/project and incident date fields.

### Release Report

Release query uses:

- `project = ReleaseProjectKey`
- `labels = ProjectLabel`
- `ReleaseDateFieldName` in the selected report period. Date-only values keep their Jira date.
  Timestamps are converted to the profile time zone. Missing or unreadable dates omit the row.
  For an ongoing period, scheduled release dates later in that period can appear.
- optional `EnvironmentFieldName = EnvironmentFieldValue`

Per release row:

- `Status`:
  current Jira issue status.
- `Tasks`:
  count of all linked work items (both inward/outward links).
- `Components`:
  count from configured components field; fallback to standard Jira `components`.
  Supports array/string/object custom-field payloads.
- `Environments`:
  values from configured environment field.
  Supports array/string/object custom-field payloads.
- `Rollback type`:
  payload from configured rollback field; if empty then `-`.
- `0` task/component values are displayed as `-`.
- Release totals:
  `Total releases`, `Hotfix count`, and `Rollbacks count` are shown after release table.
- Hot-fix detection:
  uses `HotFixRules` dictionary (`field -> values[]`).
  If release matches any configured rule, release row fields are rendered in red.

When `ReleaseReport.ComponentsFieldName` is configured, report also shows
`Components release table` after the release table with:

- `Component name`
- `Release counts` (ordered descending)

### Architecture Tasks Report

Architecture tasks query uses the raw `ArchTasks.Jql` value.

- Use `{{OpenOrResolvedInPeriod}}` for tasks open at the end of the period or resolved during it.
  The bundled legacy expression `(resolved IS EMPTY OR {{MonthResolvedClause}})` selects the same cohort.
  Fixed JQL runs as configured. Jira evaluates its field predicates when the report runs.
- You can also provide a JQL template using `{{MonthResolvedClause}}`.
  It selects tasks whose resolution at the cutoff was set during the selected period, including tasks reopened later.

Per task row:

- `Created At`:
  Jira issue creation timestamp.
- `Resolved At`:
  Jira resolution timestamp, or `-` when task is still open.
- `Days in work`:
  `Resolved At - Created At` for resolved tasks, or elapsed time up to the observation time for open tasks.
- Open tasks are rendered in red in the `Days in work` column.
- Summary line shows `Total tasks`, `Resolved`, and `Open`.

### Global Incidents Report

Global incidents query uses:

- `project = GlobalIncidents.Namespace`
- `IncidentStartFieldName` in the selected report period
- if `IncidentStartFallbackFieldName` is configured:
  the fallback supplies the date when the primary field is empty or unparseable
- optional raw `JqlFilter` clause
- fallback text-term filters derived from `SearchPhrase` when `JqlFilter` is not configured

Per incident row:

- `Incident Start UTC`
  first non-empty value from `IncidentStartFieldName`, then `IncidentStartFallbackFieldName`
- `Incident Recovery UTC`
  first non-empty value from `IncidentRecoveryFieldName`, then `IncidentRecoveryFallbackFieldName`
- `Duration` (recovery minus start when recovery is observable by the cutoff)
- `Impact`
- `Urgency`
- optional configured `AdditionalFieldNames` rendered in one column

### Unresolved 30+ Days Tasks

`Unresolved30DaysTasks.Jql` is executed without modification. Configure the complete query, including the project,
unfinished-status condition, age threshold, and ordering. The HTML and PDF sections show issue key, creation date,
issue type, assignee, status, and title. This report is a current snapshot, regardless of the selected report period.

### Roadmap

`Roadmap.Jql` selects the roadmap issues. The HTML-only section shows issue key, current status, configured roadmap
dropdown value, start date, end date, and title. `RoadmapFieldName` may be a Jira field name or id.
Start/end fields may be normal date fields or Jira interval subfield references such as
`cf[10042][startDate]` and `cf[10042][endDate]`. This report is a current snapshot.

## Duration Calculation

The first transition measures elapsed time since issue creation. Each subsequent transition measures
time since the previous change. Weekend and holiday exclusions follow calendar dates in the Jira
profile time zone. A day with a clock change can contain 23 or 25 hours.

- If `ExcludeWeekend = true`, Saturday/Sunday time is removed.
- Any date in `ExcludedDays` is removed.
- If `ShowTimeCalculationsInHoursOnly = true`, duration values are rendered strictly in hours.
  This affects incident durations, work-duration columns in transition tables, P75 per-type output, and path-group TTM/P75 labels.
- Supported date formats in `ExcludedDays`:
  `dd.MM.yyyy` and `yyyy-MM-dd`.

## Pull Request Detection

Code activity (`HasPullRequest`) is detected from issue additional fields by searching for pull request data.
The detector checks `PullRequestFieldName` first, then scans the other returned additional fields.
For a development summary it reads `count` and `stateCount` inside the `pullrequest` section.
A positive PR count indicates activity. Branch and repository counts belong to separate sections.
Legacy Jira text summaries can also supply a PR marker without a counter. These fields describe
code activity at the time the report runs.

## Configuration (`appsettings.json`)

All options live under `Jira`.

- `BaseUrl` (`string`, required):
  Jira base URL, for example `https://example.atlassian.net`.
- `Email` (`string`, required):
  Jira account email.
- `ApiToken` (`string`, required):
  Jira API token.
- `PullRequestFieldName` (`string`, optional):
  Jira field for detecting pull request activity.
- `TeamTasks` (`object`, required):
  transition and bug report settings.
- `TeamTasks.ProjectKey` (`string`, required):
  project used for transition and bug queries.
- `TeamTasks.DoneStatusName` (`string`, required):
  done status name.
- `TeamTasks.RejectStatusName` (`string`, optional):
  rejected status name.
- `TeamTasks.CustomFieldName` (`string`, optional):
  custom field name for filtering.
- `TeamTasks.CustomFieldValue` (`string`, optional):
  custom field value for filtering.
- `TeamTasks.ShowGeneralStatistics` (`bool`, optional, default `true`):
  loads and renders the current unfinished-issue counts grouped by status and issue type.
- `TeamTasks.InternalIncidentIssueNames` (`string[]`, optional):
  issue types included in the PDF-only internal incidents breakdown.
- `TeamTasks.IssueTransitions` (`object`, required):
  transition analysis settings.
- `TeamTasks.IssueTransitions.RequiredPathStages` (`string[]`, required, at least one):
  all stages must be present in issue transition path.
- `TeamTasks.IssueTransitions.IssueTypes` (`string[]`, optional):
  allowed issue types for transition analysis.
- `TeamTasks.IssueTransitions.ExcludeWeekend` (`bool`, optional, default `false`):
  exclude weekend time from durations.
- `TeamTasks.IssueTransitions.ExcludedDays` (`string[]`, optional):
  exact days excluded from durations.
- `TeamTasks.IssueTransitions.QaTransitionAnalysis` (`object`, optional):
  QA-specific HTML and PDF sections shown with the transition report. If omitted, built-in transition rules are used.
- `TeamTasks.IssueTransitions.QaTransitionAnalysis.Enabled` (`bool`, optional, default `true`):
  enables or disables the QA-specific section.
- `TeamTasks.IssueTransitions.QaTransitionAnalysis.PickupTransitions` (`object[]`, optional):
  transition rules used to measure how quickly QA takes issues in work.
- `TeamTasks.IssueTransitions.QaTransitionAnalysis.TestingTransitions` (`object[]`, optional):
  transition rules used to measure time spent in QA before release candidate.
- `TeamTasks.IssueTransitions.QaTransitionAnalysis.HoldTransitions` (`object[]`, optional):
  transition rules used to measure how long issues stayed on QA hold.
- `TeamTasks.IssueTransitions.QaTransitionAnalysis.*Transitions[].FromStatusName` (`string`, required per configured rule):
  source status name for a QA measurement rule.
- `TeamTasks.IssueTransitions.QaTransitionAnalysis.*Transitions[].ToStatusName` (`string`, required per configured rule):
  destination status name for a QA measurement rule.
- `TeamTasks.IssueTransitions.CustomTransitionAnalysis` (`object`, optional):
  PDF-only custom transition table rendered at the end of the report.
- `TeamTasks.IssueTransitions.CustomTransitionAnalysis.FromStatusName` (`string`, required when `CustomTransitionAnalysis` used):
  source status name for the configured transition.
- `TeamTasks.IssueTransitions.CustomTransitionAnalysis.ToStatusName` (`string`, required when `CustomTransitionAnalysis` used):
  destination status name for the configured transition.
- `TeamTasks.IssueTransitions.CustomTransitionAnalysis.CodeOnly` (`bool`, optional, default `false`):
  when `true`, shows only issues with detected code activity.
- `TeamTasks.IssueTransitions.CustomTransitionAnalysis.GenerateSeparateReport` (`bool`, optional, default `false`):
  when `true`, generates and opens a separate PDF containing only the custom transition analysis.
  For `Pdf.OutputPath = reports/result.pdf`, the extra file is named like `reports/CustomTransition_result_<dd_MM_yyyy>.pdf`.
- `TeamTasks.BugRatio` (`object`, optional):
  bug ratio settings.
- `TeamTasks.BugRatio.BugIssueNames` (`string[]`, optional):
  issue types treated as bug-like.
- `TeamTasks.BugRatio.ReporducedOnProd` (`string`, optional):
  Jira field name or id that marks a bug as reproduced on production. The property name intentionally follows
  the spelling used by the current configuration contract.
- `TeamTasks.TestCoverage` (`object`, optional):
  automated test coverage settings.
- `TeamTasks.TestCoverage.Enabled` (`bool`, optional, default `true`):
  enables coverage loading and report sections.
- `TeamTasks.TestCoverage.IssueTypes` (`string[]`, optional):
  completed issue types included in the coverage denominator; defaults to `["SuperTask"]`.
- `TeamTasks.TestCoverage.TestProjectKey` (`string`, optional):
  project key expected for linked automated-test tasks; defaults to `QA`.
- `TeamTasks.TestCoverage.LinkName` (`string`, optional):
  exact Jira issue-link relation text used to identify covered tasks; defaults to `is tested by`.
- `ReleaseReport` (`object`, optional):
  release report settings.
- `ArchTasks` (`object`, optional):
  architecture-tasks report settings.
- `ArchTasks.Jql` (`string`, required when `ArchTasks` used):
  raw JQL or JQL template used to load architecture-review items.
  Example:
  `project = CORE AND type = "Architecture Review" AND {{OpenOrResolvedInPeriod}} ORDER BY created ASC`
- `Unresolved30DaysTasks` (`object`, optional):
  enables the current unresolved-task snapshot when it contains a non-empty `Jql`.
- `Unresolved30DaysTasks.Jql` (`string`, optional):
  complete raw JQL executed without modification.
- `Roadmap` (`object`, optional):
  enables the current HTML-only roadmap snapshot. `Jql` and `RoadmapFieldName` must be provided together.
- `Roadmap.Jql` (`string`, required when `Roadmap` used):
  complete raw JQL selecting roadmap issues.
- `Roadmap.RoadmapFieldName` (`string`, required when `Roadmap` used):
  Jira field name or id containing the roadmap dropdown value.
- `Roadmap.StartDateFieldName` (`string`, optional, default `Start date`):
  Jira date field or interval subfield reference used as the start date.
- `Roadmap.EndDateFieldName` (`string`, optional, default `End date`):
  Jira date field or interval subfield reference used as the end date.
- `ReleaseReport.ReleaseProjectKey` (`string`, required when `ReleaseReport` used):
  project containing release issues.
- `ReleaseReport.ProjectLabel` (`string`, required when `ReleaseReport` used):
  label filter for releases.
- `ReleaseReport.ReleaseDateFieldName` (`string`, required when `ReleaseReport` used):
  Jira field display name storing release date.
- `ReleaseReport.ComponentsFieldName` (`string`, optional):
  Jira field name for components counting.
- `ReleaseReport.EnvironmentFieldName` (`string`, optional):
  Jira field name or Jira field id used both for release filtering and for displaying environments in the release table.
- `ReleaseReport.EnvironmentFieldValue` (`string`, optional):
  Jira environment value used for release filtering.
- `ReleaseReport.RollbackFieldName` (`string`, optional, default `Rollback type`):
  Jira field name for rollback payload in release table.
- `ReleaseReport.HotFixRules` (`object`, optional, default `{ "Change type": ["Emergency"] }`):
  hot-fix rules dictionary where key is Jira field name and value is list of accepted marker values.
  Issue is treated as hot-fix when any rule matches.

Notes:

- Jira can use different environment fields in different projects.
- In some projects, the environment data can be stored in a field with display name like `Environment`.
- In other projects, the same data can be stored in a different field, for example `Environments`, or only be reliably addressable by custom field id.
- If the release report is empty, verify `ReleaseProjectKey`, the selected report period, and the actual Jira field used for environments in that project.
- `Pdf` (`object`, optional):
  PDF settings.
- `Html` (`object`, optional):
  HTML report settings.
- `GlobalIncidents` (`object`, optional):
  global incidents report settings.
- `GlobalIncidents.Namespace` (`string`, optional, default `Incidents`):
  Jira namespace/project used for incidents search.
- `GlobalIncidents.JqlFilter` (`string`, optional):
  raw JQL clause appended to the global-incidents query.
  When configured, it takes precedence over `SearchPhrase`.
- `GlobalIncidents.SearchPhrase` (`string`, optional):
  legacy free-text filter split into Jira `text ~ "<term>*"` terms.
  Used only when `JqlFilter` is not configured.
- `GlobalIncidents.IncidentStartFieldName` (`string`, optional, default `Incident Start date/time UTC`):
  primary Jira field name storing incident start.
- `GlobalIncidents.IncidentStartFallbackFieldName` (`string`, optional):
  fallback Jira field name used when primary start field is empty.
- `GlobalIncidents.IncidentRecoveryFieldName` (`string`, optional, default `Incident Recovery date/time UTC`):
  primary Jira field name storing incident recovery.
- `GlobalIncidents.IncidentRecoveryFallbackFieldName` (`string`, optional):
  fallback Jira field name used when primary recovery field is empty.
- `GlobalIncidents.ImpactFieldName` (`string`, optional, default `Impact`):
  Jira field name used for impact output.
- `GlobalIncidents.UrgencyFieldName` (`string`, optional, default `Urgency`):
  Jira field name used for urgency output.
- `GlobalIncidents.AdditionalFieldNames` (`string[]`, optional):
  extra Jira field names shown in an aggregated `Additional fields` column.
- `Pdf.Enabled` (`bool`, optional, default `true`):
  enables PDF generation.
- `Pdf.OpenAfterGeneration` (`bool`, optional, default `true`):
  opens generated PDF in the system default viewer after save.
- `Pdf.OutputPath` (`string`, optional, default `jiraflowinspector-report.pdf`):
  output file path.
  Actual file name gets date suffix `_<dd_MM_yyyy>` before extension.
- `Html.Enabled` (`bool`, optional, default `true`):
  enables standalone HTML report generation.
- `Html.OpenAfterGeneration` (`bool`, optional, default `false`):
  opens generated HTML in the system default browser after save.
- `Html.OutputPath` (`string`, optional, default `jiraflowinspector-report.html`):
  output file path.
  Actual file name gets date suffix `_<dd_MM_yyyy>` before extension.
- `ShowTimeCalculationsInHoursOnly` (`bool`, optional, default `false`):
  renders duration values strictly in hours instead of day-based work metrics/default duration labels.
- `MonthLabel` (`string`, optional, format `yyyy-MM`):
  month-based reporting period.
- `From` (`string`, optional, format `dd.MM.yyyy` or `yyyy-MM-dd`):
  explicit report start date. Must be used together with `To`.
- `To` (`string`, optional, format `dd.MM.yyyy` or `yyyy-MM-dd`):
  explicit report end date. Must be used together with `From`.
- `MonthLabel` and `From`/`To` are mutually exclusive.
- `CreatedAfter` (`string`, optional, format `yyyy-MM-dd`):
  created-date lower bound for transition source query.
- `RetryCount` (`int`, optional, range `0..10`, default `0`):
  additional attempts after network errors, timeouts, HTTP 408, 429 or server errors.
  A positive `Retry-After` takes precedence and is capped at two minutes. Otherwise the delay starts
  at 200 ms, doubles up to 30 seconds, and includes up to 100 ms of random jitter.

## Example Configuration

```json
{
  "Jira": {
    "BaseUrl": "https://example.atlassian.net",
    "Email": "user@example.com",
    "ApiToken": "your-jira-api-token",
    "PullRequestFieldName": "customfield_123",
    "TeamTasks": {
      "ProjectKey": "AAA",
      "DoneStatusName": "Done",
      "RejectStatusName": "Reject",
      "IssueTransitions": {
        "RequiredPathStages": [ "Code Review", "Release Candidate" ],
        "IssueTypes": [ "Task", "Bug", "Subtask" ],
        "ExcludeWeekend": true,
        "ExcludedDays": [
          "01.01.2026",
          "02.01.2026"
        ],
        "QaTransitionAnalysis": {
          "Enabled": true,
          "PickupTransitions": [
            {
              "FromStatusName": "Quality Assurance",
              "ToStatusName": "QA IN PROGRESS"
            }
          ],
          "TestingTransitions": [
            {
              "FromStatusName": "QA in progress",
              "ToStatusName": "Release Candidate"
            },
            {
              "FromStatusName": "QA",
              "ToStatusName": "Release Candidate"
            }
          ],
          "HoldTransitions": [
            {
              "FromStatusName": "QA on hold",
              "ToStatusName": "QA IN PROGRESS"
            }
          ]
        },
        "CustomTransitionAnalysis": {
          "FromStatusName": "Release Candidate",
          "ToStatusName": "Done",
          "CodeOnly": true,
          "GenerateSeparateReport": true
        }
      },
      "BugRatio": {
        "BugIssueNames": [ "Bug" ],
        "ReporducedOnProd": "Reproduced on prod"
      },
      "InternalIncidentIssueNames": [ "Incident" ],
      "ShowGeneralStatistics": true,
      "CustomFieldName": "Team",
      "CustomFieldValue": "Team1"
    },
    "ReleaseReport": {
      "ReleaseProjectKey": "RLS",
      "ProjectLabel": "AAA",
      "ReleaseDateFieldName": "Change completion date",
      "ComponentsFieldName": "Components",
      "EnvironmentFieldName": "your-environment-field-name-or-id",
      "EnvironmentFieldValue": "your-environment-filter-value",
      "RollbackFieldName": "Rollback type",
      "HotFixRules": {
        "Change type": [ "Emergency" ],
        "Change reason": [ "Repair", "Mitigation" ]
      }
    },
    "ArchTasks": {
      "Jql": "project = CORE AND type = \"Architecture Review\" AND {{OpenOrResolvedInPeriod}} ORDER BY created ASC"
    },
    "Unresolved30DaysTasks": {
      "Jql": "project = AAA AND statusCategory != Done AND created <= -30d ORDER BY created ASC"
    },
    "Roadmap": {
      "Jql": "project = PLAN AND issuetype = Idea",
      "RoadmapFieldName": "Roadmap",
      "StartDateFieldName": "Start date",
      "EndDateFieldName": "End date"
    },
    "GlobalIncidents": {
      "Namespace": "Incidents",
      "JqlFilter": "(\"Incident categorization\" = SERVICE OR labels = SERVICE OR summary ~ \"SERVICE\") AND (summary ~ \"disab*\" OR summary ~ \"unavail*\" OR summary ~ \"downtime\")",
      "IncidentStartFieldName": "Incident Start date/time UTC",
      "IncidentStartFallbackFieldName": "Incident Start date/time user timezone",
      "IncidentRecoveryFieldName": "Incident Recovery date/time UTC",
      "IncidentRecoveryFallbackFieldName": "Incident Recovery date/time user timezone",
      "ImpactFieldName": "Impact",
      "UrgencyFieldName": "Urgency",
      "AdditionalFieldNames": [ "Business Impact" ]
    },
    "Pdf": {
      "Enabled": true,
      "OpenAfterGeneration": true,
      "OutputPath": "jiraflowinspector-report.pdf"
    },
    "Html": {
      "Enabled": true,
      "OpenAfterGeneration": false,
      "OutputPath": "jiraflowinspector-report.html"
    },
    "MonthLabel": "2026-02",
    //"From": "16.03.2026",
    //"To": "29.03.2026",
    "ShowTimeCalculationsInHoursOnly": false,
    "CreatedAfter": "2026-01-01",
    "RetryCount": 0
  }
}
```

## Build And Run

Build with the .NET 10 SDK. Keep Git history and release tags available when building from a checkout.

```bash
dotnet restore src/JiraMetrics.slnx
dotnet run --project src/JiraMetrics/JiraMetrics.csproj
```

The first console line identifies the running binary, for example `JiraFlowInspector 1.1.1`.
MinVer embeds the version at build time. A release commit tagged `v1.1.1` builds as `1.1.1`.
Commits after a release get a prerelease version with their Git height. To build an archive with a
known version, supply it explicitly, for example `dotnet publish src/JiraMetrics -c Release -p:MinVerVersionOverride=1.2.0`.
The published application can display its version without a Git checkout.

At startup the host uses `appsettings.json` in the working directory if present, otherwise the copy
next to the binary. Standard .NET host configuration applies in increasing priority from JSON to
environment-specific JSON, environment variables, and command-line arguments. For example, set
`Jira__MonthLabel=2026-11` or pass `--Jira:MonthLabel=2026-11` after `--` in `dotnet run`.
Relative report output paths resolve from the working directory. Supply Jira credentials locally.

| Exit code | Meaning |
| --- | --- |
| 0 | Report workflow completed. Failures confined to optional sections or individual timelines appear in the report diagnostics. |
| 1 | Jira configuration failed options validation, authentication failed, or required report data could not be loaded. |
| 2 | The host received a cancellation request during the reporting workflow. |
| 3 | At least one configured report output failed. The remaining outputs are still attempted. |

Run the tests and measure application code coverage with the solution's Coverlet collector.

```bash
dotnet test src/JiraMetrics.slnx -c Release --collect:"XPlat Code Coverage"
```

The collector writes `coverage.cobertura.xml` under the test project's `TestResults` directory.
Its line and branch rates measure application code. The report's *Automated Test Coverage* section
measures Jira issue links.

## Output Screenshot

>For demonstration purposes, the program output shown in the screenshots uses synthetic data to avoid exposing information from real repositories and users.


### Console
<img src="Jira1.png" alt="Output1">
<img src="Jira2.png" alt="Output2">

### PDF
<img src="Jira3.png" alt="Output3">
<img src="Jira4.png" alt="Output4">
<img src="Jira5.png" alt="Output5">
