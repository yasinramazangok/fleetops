using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FleetOps.Api.Features.Telemetry;

/// <summary>Registers the Telemetry feature.</summary>
public static class TelemetryServiceCollectionExtensions
{
    /// <summary>Binds the gateway options and registers the ingestion service.</summary>
    public static IServiceCollection AddTelemetryFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<GatewayOptions>(configuration.GetSection(GatewayOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<TelemetryIngestionService>();
        return services;
    }
}
