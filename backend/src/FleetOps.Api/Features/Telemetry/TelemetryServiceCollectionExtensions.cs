using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FleetOps.Api.Features.Telemetry;

public static class TelemetryServiceCollectionExtensions
{
    public static IServiceCollection AddTelemetryFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<GatewayOptions>(configuration.GetSection(GatewayOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<TelemetryIngestionService>();
        return services;
    }
}
