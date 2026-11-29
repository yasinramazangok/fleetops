using System.Text.Json.Serialization;
using FleetOps.Api.Features.Drones;

namespace FleetOps.Api.Realtime;

/// <summary>Registers and maps the real-time feature (ADR-007).</summary>
public static class RealtimeServiceCollectionExtensions
{
    /// <summary>Adds SignalR with string enums and the SignalR implementation of <see cref="IDroneStateNotifier"/>.</summary>
    public static IServiceCollection AddRealtimeFeature(this IServiceCollection services)
    {
        // The hub protocol has its own serializer options; enums go out as strings, as in REST.
        services.AddSignalR().AddJsonProtocol(options =>
            options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddSingleton<IDroneStateNotifier, SignalRDroneStateNotifier>();
        return services;
    }

    /// <summary>Maps the hub at <c>/hubs/fleet</c>; only authenticated users may connect.</summary>
    public static IEndpointRouteBuilder MapFleetHub(this IEndpointRouteBuilder app)
    {
        app.MapHub<FleetHub>(FleetHub.Path).RequireAuthorization();
        return app;
    }
}
