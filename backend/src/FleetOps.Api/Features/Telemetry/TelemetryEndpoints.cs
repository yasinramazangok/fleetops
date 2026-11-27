using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace FleetOps.Api.Features.Telemetry;

public static class TelemetryEndpoints
{
    public const string GatewayKeyHeader = "X-Gateway-Key";

    public static IEndpointRouteBuilder MapTelemetryEndpoints(this IEndpointRouteBuilder app)
    {
        // Authenticated by the gateway key, not by user JWTs.
        app.MapPost("/api/telemetry", IngestAsync).AllowAnonymous();
        return app;
    }

    private static async Task<Results<Ok<TelemetryIngestResponse>, ValidationProblem, ProblemHttpResult>> IngestAsync(
        HttpRequest request,
        TelemetryMessage message,
        IOptions<GatewayOptions> gatewayOptions,
        TimeProvider timeProvider,
        TelemetryIngestionService ingestionService,
        CancellationToken cancellationToken)
    {
        if (!IsValidGatewayKey(request.Headers[GatewayKeyHeader].ToString(), gatewayOptions.Value.Key))
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Missing or invalid gateway key.");
        }

        var errors = message.Validate(timeProvider.GetUtcNow());
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var result = await ingestionService.IngestAsync(message, cancellationToken);
        return result == TelemetryIngestResult.UnknownDrone
            ? TypedResults.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "Unknown drone serial number.")
            : TypedResults.Ok(new TelemetryIngestResponse(result));
    }

    /// <summary>Constant-time comparison; hashing first means the key length does not leak either.</summary>
    private static bool IsValidGatewayKey(string provided, string expected)
    {
        if (string.IsNullOrEmpty(provided) || string.IsNullOrEmpty(expected))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(provided)),
            SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
    }
}
