namespace FleetOps.Api.Features.Flights;

/// <summary>Registers the Flights feature.</summary>
public static class FlightsServiceCollectionExtensions
{
    /// <summary>Registers the flight queries (scoped, like the DbContext).</summary>
    public static IServiceCollection AddFlightsFeature(this IServiceCollection services)
    {
        services.AddScoped<FlightQueryService>();
        return services;
    }
}
