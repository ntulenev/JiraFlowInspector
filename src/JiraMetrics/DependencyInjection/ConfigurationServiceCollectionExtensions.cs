using System.Diagnostics.CodeAnalysis;

using JiraMetrics.Models.Configuration;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JiraMetrics.DependencyInjection;

/// <summary>
/// Registers application configuration services.
/// </summary>
internal static class ConfigurationServiceCollectionExtensions
{
    /// <summary>
    /// Registers raw Jira options and validated report settings.
    /// </summary>
    /// <param name="services">Service collection for the application host.</param>
    /// <param name="configuration">Configuration supplied by the host.</param>
    [SuppressMessage("ApiDesign", "RS0030:Do not use banned APIs",
        Justification = "This DI registration owns configuration binding.")]
    public static IServiceCollection AddJiraConfiguration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        _ = services
            .AddOptions<JiraOptions>()
            .Bind(configuration.GetSection(JiraOptions.SECTION_NAME))
            .ValidateDataAnnotations();

        _ = services.AddOptions<AppSettings>().ValidateOnStart();
        return services.AddSingleton<IOptionsFactory<AppSettings>, AppSettingsFactory>();
    }
}
