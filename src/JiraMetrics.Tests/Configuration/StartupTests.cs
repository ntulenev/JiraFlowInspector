using System.Diagnostics;
using System.Reflection;

using FluentAssertions;

using JiraMetrics.Models.Configuration;

namespace JiraMetrics.Tests.Configuration;

public sealed class StartupTests
{
    [Theory]
    [InlineData(true, "cli-date")]
    [InlineData(false, "environment-date")]
    public async Task StartupPrintsVersionAndValidatesEffectiveSettings(
        bool useCommandLine,
        string expectedDate)
    {
        var application = typeof(AppSettings).Assembly;
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "appsettings.json"), /*lang=json,strict*/ """
                {
                  "Jira": {
                    "BaseUrl": "http://127.0.0.1",
                    "Email": "user@example.com",
                    "ApiToken": "example",
                    "TeamTasks": {
                      "ProjectKey": "APP",
                      "DoneStatusName": "Done",
                      "IssueTransitions": {
                        "RequiredPathStages": ["Review"],
                        "ExcludedDays": ["file-date"]
                      }
                    }
                  }
                }
                """);
            var start = new ProcessStartInfo("dotnet")
            {
                UseShellExecute = false,
                WorkingDirectory = directory.FullName,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            start.ArgumentList.Add(application.Location);
            start.Environment["Jira__TeamTasks__IssueTransitions__ExcludedDays__0"] = "environment-date";
            if (useCommandLine)
            {
                start.ArgumentList.Add("--Jira:TeamTasks:IssueTransitions:ExcludedDays:0=cli-date");
            }

            using var process = Process.Start(start)!;
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            await Task.WhenAll(stdout, stderr, process.WaitForExitAsync())
                .WaitAsync(TimeSpan.FromSeconds(30));
            var output = await stdout;
            var version = application.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

            version.Should().MatchRegex(@"^\d+\.\d+\.\d+(?:-[\w.-]+)?(?:\+[\w.-]+)?$");
            output.Should().StartWith($"JiraFlowInspector {version}{Environment.NewLine}");
            output.Should().Contain($"Invalid excluded day '{expectedDate}'");
            process.ExitCode.Should().Be((int)JiraApplicationExitCode.ReportLoadFailed);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
