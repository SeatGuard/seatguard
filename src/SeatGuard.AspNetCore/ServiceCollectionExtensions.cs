using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SeatGuard.Graph;

namespace SeatGuard.AspNetCore;

/// <summary>DI registration for SeatGuard.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers SeatGuard with Microsoft Graph usageRights, an in-memory cache and the OBO token provider.
    /// The host must also call <c>AddMicrosoftIdentityWebApi(...).EnableTokenAcquisitionToCallDownstreamApi()</c>.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="configuration">The "SeatGuard" configuration section.</param>
    public static IServiceCollection AddSeatGuard(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<SeatGuardOptions>()
            .Bind(configuration)
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<SeatGuardOptions>, SeatGuardOptionsValidator>());

        services.AddOptions<GraphUsageRightsOptions>()
            .Bind(configuration.GetSection("Graph"));
        services.TryAddSingleton(sp => sp.GetRequiredService<IOptions<GraphUsageRightsOptions>>().Value);

        services.AddMemoryCache();
        services.TryAddSingleton<ILicenseCache, MemoryLicenseCache>();
        services.TryAddSingleton(TimeProvider.System);

        services.TryAddScoped<IGraphAccessTokenProvider, OboGraphTokenProvider>();
        services.AddHttpClient<GraphUsageRightsSource>((sp, client) =>
        {
            var graphOptions = sp.GetRequiredService<GraphUsageRightsOptions>();
            client.BaseAddress = graphOptions.BaseAddress;
            client.Timeout = graphOptions.Timeout;
        });
        services.TryAddTransient<IUsageRightsSource>(sp => sp.GetRequiredService<GraphUsageRightsSource>());

        // Demo/test mode: replace Graph with configured fake rights ("SeatGuard:Simulation").
        var simulation = configuration.GetSection("Simulation").Get<SimulationOptions>() ?? new SimulationOptions();
        if (simulation.Enabled)
        {
            services.Replace(ServiceDescriptor.Singleton<IUsageRightsSource>(sp => new SimulatedUsageRightsSource(
                simulation,
                sp.GetRequiredService<ILogger<SimulatedUsageRightsSource>>())));
        }

        services.TryAddScoped<ILicenseGuard>(sp => new LicenseGuard(
            sp.GetRequiredService<IUsageRightsSource>(),
            sp.GetRequiredService<ILicenseCache>(),
            sp.GetRequiredService<IOptions<SeatGuardOptions>>().Value,
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<LicenseGuard>>()));

        return services;
    }

    private sealed class SeatGuardOptionsValidator : IValidateOptions<SeatGuardOptions>
    {
        public ValidateOptionsResult Validate(string? name, SeatGuardOptions options)
        {
            var errors = options.Validate();
            return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
        }
    }
}
