namespace FleetOps.Api.Features.Drones;

public static class DronesServiceCollectionExtensions
{
    public static IServiceCollection AddDronesFeature(this IServiceCollection services)
    {
        services.AddScoped<DroneAccess>();
        services.AddScoped<DroneQueryService>();
        return services;
    }
}
