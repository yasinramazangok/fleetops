using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FleetOps.Api.Features.Connectivity;

/// <summary>Registers the Connectivity feature.</summary>
public static class ConnectivityServiceCollectionExtensions
{
    /// <summary>Binds the thresholds and registers the staleness service and its background monitor.</summary>
    public static IServiceCollection AddConnectivityFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ConnectivityOptions>(configuration.GetSection(ConnectivityOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ConnectivityService>();
        services.AddHostedService<ConnectivityMonitor>();
        return services;
    }
}
