// Composition root: registers the feature modules, validates configuration (fail fast), migrates and seeds in
// Development only, then maps the endpoints and the SignalR hub.
using System.Text.Json.Serialization;
using FleetOps.Api.Common;
using FleetOps.Api.Data;
using FleetOps.Api.Features.Auth;
using FleetOps.Api.Features.Connectivity;
using FleetOps.Api.Features.Drones;
using FleetOps.Api.Features.Flights;
using FleetOps.Api.Features.Telemetry;
using FleetOps.Api.Realtime;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// "Request starting …" logs the query string, which carries the JWT on /hubs/fleet (ADR-007).
// A filter added in code takes precedence over configuration, so it cannot be re-enabled by config.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);

builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddDbContext<AppDbContext>((services, options) => options
    .UseNpgsql(services.GetRequiredService<IConfiguration>().GetConnectionString("FleetOps"))
    .UseSnakeCaseNamingConvention());

builder.Services.AddAuthFeature(builder.Configuration);
builder.Services.AddTelemetryFeature(builder.Configuration);
builder.Services.AddDronesFeature();
builder.Services.AddFlightsFeature();
builder.Services.AddConnectivityFeature(builder.Configuration);
builder.Services.AddRealtimeFeature();

var app = builder.Build();

app.ValidateStartupConfiguration();
await app.InitializeDatabaseAsync();

app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapAuthEndpoints();
app.MapTelemetryEndpoints();
app.MapDroneEndpoints();
app.MapFlightEndpoints();
app.MapFleetHub();

await app.RunAsync();

/// <summary>Public entry-point type so the integration tests can host the API with <c>WebApplicationFactory&lt;Program&gt;</c>.</summary>
public partial class Program;
