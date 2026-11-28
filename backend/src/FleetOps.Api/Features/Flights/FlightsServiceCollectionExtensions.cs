namespace FleetOps.Api.Features.Flights;

public static class FlightsServiceCollectionExtensions
{
    public static IServiceCollection AddFlightsFeature(this IServiceCollection services)
    {
        services.AddScoped<FlightQueryService>();
        return services;
    }
}
