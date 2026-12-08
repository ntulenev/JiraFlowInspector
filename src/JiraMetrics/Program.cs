using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

Console.OutputEncoding = Encoding.UTF8;
var version = typeof(Program).Assembly
    .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
WriteStartupMessage($"JiraFlowInspector {version}");
WriteStartupMessage("Loading configuration and building application host...");

const string settingsFileName = "appsettings.json";
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = File.Exists(settingsFileName)
        ? Directory.GetCurrentDirectory()
        : AppContext.BaseDirectory
});

// The composition root passes the host configuration to the options registration.
#pragma warning disable RS0030
builder.Services.AddJiraConfiguration(builder.Configuration);
#pragma warning restore RS0030

builder.Services
    .AddJiraTransport()
    .AddJiraApi()
    .AddJiraLogic()
    .AddJiraPresentation()
    .AddJiraHtml()
    .AddJiraPdf()
    .AddJiraApplication();

using var host = builder.Build();
WriteStartupMessage("Application host built. Starting services...");
try
{
    await host.StartAsync().ConfigureAwait(false);
}
catch (OptionsValidationException ex)
{
    WriteStartupMessage($"Invalid Jira configuration. {ex.Message}");
    return (int)JiraApplicationExitCode.ReportLoadFailed;
}

WriteStartupMessage("Services started. Launching Jira workflow...");

var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
using var reportRunScope = host.Services.CreateScope();
var app = reportRunScope.ServiceProvider.GetRequiredService<IJiraApplication>();
var exitCode = JiraApplicationExitCode.Success;

try
{
    exitCode = await app.RunAsync(lifetime.ApplicationStopping).ConfigureAwait(false);
}
catch (OperationCanceledException) when (lifetime.ApplicationStopping.IsCancellationRequested)
{
    exitCode = JiraApplicationExitCode.Canceled;
}
finally
{
    await host.StopAsync(CancellationToken.None).ConfigureAwait(false);
}

return (int)exitCode;

[SuppressMessage("Globalization", "CA1303:Do not pass literals as localized parameters", Justification = "Startup progress messages are internal CLI status output.")]
static void WriteStartupMessage(string message)
{
    Console.WriteLine(message);
}

