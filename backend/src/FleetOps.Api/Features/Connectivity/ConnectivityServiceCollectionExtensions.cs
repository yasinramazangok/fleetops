using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FleetOps.Api.Features.Connectivity;

public static class ConnectivityServiceCollectionExtensions
{
    public static IServiceCollection AddConnectivityFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ConnectivityOptions>(configuration.GetSection(ConnectivityOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ConnectivityService>();
        services.AddHostedService<ConnectivityMonitor>();
        return services;
    }
}
