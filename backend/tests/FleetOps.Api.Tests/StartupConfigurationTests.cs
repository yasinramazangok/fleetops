using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FleetOps.Api.Tests;

/// <summary>Fail-fast startup checks (ADR-005): dev-only keys outside Development, short or missing keys, bad thresholds, and migrate-on-startup outside Development.</summary>
public sealed class StartupConfigurationTests
{
    private const string DevOnlyKey = "dev-only-change-me-not-for-production-0000000000000000";
    private const string DevOnlyGatewayKey = "dev-only-gateway-key-not-for-production-0000000000";
    private const string ProductionSigningKey = "test-production-signing-key-0123456789abcdef";
    private const string ProductionGatewayKey = "test-production-gateway-key-0123456789abcdef";
    private const string DummyConnectionString = "Host=localhost;Database=unused;Username=unused;Password=unused";

    [Fact]
    public async Task Starts_in_Development_with_dev_only_key()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var factory = CreateFactory("Development", new() { ["Jwt:SigningKey"] = DevOnlyKey });
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health", cts.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void Fails_in_Production_with_dev_only_key()
    {
        using var factory = CreateFactory("Production", new()
        {
            ["ConnectionStrings:FleetOps"] = DummyConnectionString,
            ["Jwt:SigningKey"] = DevOnlyKey,
        });

        var error = AssertStartupFails(factory);

        Assert.Contains("dev-only key and cannot be used outside Development", error.Message);
        Assert.DoesNotContain(DevOnlyKey, error.Message);
    }

    [Fact]
    public void Fails_when_key_shorter_than_32_bytes()
    {
        const string shortKey = "dev-only-too-short";
        using var factory = CreateFactory("Development", new() { ["Jwt:SigningKey"] = shortKey });

        var error = AssertStartupFails(factory);

        Assert.Contains("at least 32 bytes", error.Message);
        Assert.DoesNotContain(shortKey, error.Message);
    }

    [Fact]
    public void Fails_when_key_missing()
    {
        using var factory = CreateFactory("Development", new() { ["Jwt:SigningKey"] = "" });

        var error = AssertStartupFails(factory);

        Assert.Contains("Jwt:SigningKey is not configured", error.Message);
    }

    [Fact]
    public void Fails_when_migrate_on_startup_is_enabled_outside_Development()
    {
        using var factory = CreateFactory("Production", new()
        {
            ["ConnectionStrings:FleetOps"] = DummyConnectionString,
            ["Jwt:SigningKey"] = ProductionSigningKey,
            ["Gateway:Key"] = ProductionGatewayKey,
            ["Database:MigrateOnStartup"] = "true",
        });

        var error = AssertStartupFails(factory);

        Assert.Contains("Database:MigrateOnStartup is only allowed in Development", error.Message);
    }

    [Fact]
    public void Fails_in_Production_with_dev_only_gateway_key()
    {
        using var factory = CreateFactory("Production", new()
        {
            ["ConnectionStrings:FleetOps"] = DummyConnectionString,
            ["Jwt:SigningKey"] = ProductionSigningKey,
            ["Gateway:Key"] = DevOnlyGatewayKey,
        });

        var error = AssertStartupFails(factory);

        Assert.Contains("Gateway:Key is a dev-only key and cannot be used outside Development", error.Message);
        Assert.DoesNotContain(DevOnlyGatewayKey, error.Message);
    }

    [Fact]
    public void Fails_when_gateway_key_shorter_than_32_bytes()
    {
        const string shortKey = "dev-only-gw-short";
        using var factory = CreateFactory("Development", new() { ["Gateway:Key"] = shortKey });

        var error = AssertStartupFails(factory);

        Assert.Contains("Gateway:Key must be at least 32 bytes", error.Message);
        Assert.DoesNotContain(shortKey, error.Message);
    }

    [Theory]
    [InlineData("5", "60", "60", "Connectivity:StaleAfterSeconds must be greater than 0 and less than Connectivity:OfflineAfterSeconds")]
    [InlineData("5", "61", "60", "Connectivity:StaleAfterSeconds must be greater than 0 and less than Connectivity:OfflineAfterSeconds")]
    [InlineData("5", "0", "60", "Connectivity:StaleAfterSeconds must be greater than 0 and less than Connectivity:OfflineAfterSeconds")]
    [InlineData("0", "10", "60", "Connectivity:CheckIntervalSeconds must be greater than 0")]
    public void Fails_with_invalid_connectivity_thresholds(string interval, string stale, string offline, string expected)
    {
        using var factory = CreateFactory("Development", new()
        {
            ["Connectivity:CheckIntervalSeconds"] = interval,
            ["Connectivity:StaleAfterSeconds"] = stale,
            ["Connectivity:OfflineAfterSeconds"] = offline,
        });

        var error = AssertStartupFails(factory);

        Assert.Contains(expected, error.Message);
    }

    private static WebApplicationFactory<Program> CreateFactory(string environment, Dictionary<string, string?> settings) =>
        new FleetOpsApiFactory().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(settings));
        });

    private static InvalidOperationException AssertStartupFails(WebApplicationFactory<Program> factory)
    {
        var exception = Record.Exception(() => factory.CreateClient());
        Assert.NotNull(exception);

        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is InvalidOperationException invalidOperation)
            {
                return invalidOperation;
            }
        }

        Assert.Fail($"Expected an InvalidOperationException, got {exception.GetType().Name}: {exception.Message}");
        throw new InvalidOperationException("Unreachable");
    }
}
