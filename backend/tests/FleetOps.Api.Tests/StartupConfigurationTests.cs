using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FleetOps.Api.Tests;

public sealed class StartupConfigurationTests
{
    private const string DevOnlyKey = "dev-only-change-me-not-for-production-0000000000000000";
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
            ["Jwt:SigningKey"] = "test-production-signing-key-0123456789abcdef",
            ["Database:MigrateOnStartup"] = "true",
        });

        var error = AssertStartupFails(factory);

        Assert.Contains("Database:MigrateOnStartup is only allowed in Development", error.Message);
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
