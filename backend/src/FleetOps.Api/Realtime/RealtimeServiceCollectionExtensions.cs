using System.Text.Json.Serialization;
using FleetOps.Api.Features.Drones;

namespace FleetOps.Api.Realtime;

public static class RealtimeServiceCollectionExtensions
{
    public static IServiceCollection AddRealtimeFeature(this IServiceCollection services)
    {
        // The hub protocol has its own serializer options; enums go out as strings, as in REST.
        services.AddSignalR().AddJsonProtocol(options =>
            options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddSingleton<IDroneStateNotifier, SignalRDroneStateNotifier>();
        return services;
    }

    public static IEndpointRouteBuilder MapFleetHub(this IEndpointRouteBuilder app)
    {
        app.MapHub<FleetHub>(FleetHub.Path).RequireAuthorization();
        return app;
    }
}
