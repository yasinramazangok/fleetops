namespace FleetOps.Api.Features.Drones;

/// <summary>Registers the Drones feature.</summary>
public static class DronesServiceCollectionExtensions
{
    /// <summary>Registers the access rule and the drone queries (scoped, like the DbContext).</summary>
    public static IServiceCollection AddDronesFeature(this IServiceCollection services)
    {
        services.AddScoped<DroneAccess>();
        services.AddScoped<DroneQueryService>();
        return services;
    }
}
