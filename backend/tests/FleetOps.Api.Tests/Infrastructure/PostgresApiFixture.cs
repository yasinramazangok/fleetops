using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FleetOps.Api.Common;
using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace FleetOps.Api.Tests.Infrastructure;

/// <summary>The xUnit collection that shares one <see cref="PostgresApiFixture"/>; its tests run one after another.</summary>
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<PostgresApiFixture>
{
    public const string Name = "Database";
}

/// <summary>A user created by the fixture; all test users share <see cref="PostgresApiFixture.Password"/>.</summary>
public sealed record TestUser(Guid Id, string Email, string DisplayName, UserRole Role);

/// <summary>
/// One PostgreSQL container per test collection, migrated, with the fixture's own users.
/// The API runs in Development (dev JWT key) with migrate-on-startup off.
/// </summary>
public sealed class PostgresApiFixture : IAsyncLifetime
{
    public const string Password = "Test-Password-1!";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();
    private FleetOpsApiFactory? _baseFactory;
    private WebApplicationFactory<Program>? _factory;

    public WebApplicationFactory<Program> Factory =>
        _factory ?? throw new InvalidOperationException("Fixture is not initialized.");

    public TestUser Admin { get; } = new(Guid.CreateVersion7(), "admin@test.local", "Test Admin", UserRole.Admin);
    public TestUser Operator { get; } = new(Guid.CreateVersion7(), "operator@test.local", "Test Operator", UserRole.Operator);

    /// <summary>Starts the container, points the API at it, applies the migrations and adds the fixture users.</summary>
    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        _baseFactory = new FleetOpsApiFactory();
        _factory = _baseFactory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:FleetOps"] = _container.GetConnectionString() })));

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        db.Users.AddRange(ToEntity(Admin), ToEntity(Operator));
        await db.SaveChangesAsync();
    }

    /// <summary>Creates a user with a unique email and <see cref="Password"/>.</summary>
    public async Task<TestUser> CreateUserAsync(UserRole role)
    {
        var id = Guid.CreateVersion7();
        var testUser = new TestUser(id, $"{role.ToString().ToLowerInvariant()}-{id:N}@test.local", $"Test {role}", role);

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Users.Add(ToEntity(testUser));
        await db.SaveChangesAsync();
        return testUser;
    }

    /// <summary>Creates a drone with a unique serial number and no state.</summary>
    public async Task<Drone> CreateDroneAsync(string name = "Test UAV")
    {
        var drone = new Drone
        {
            Id = Guid.CreateVersion7(),
            SerialNumber = $"TEST-{Guid.NewGuid():N}",
            Name = name,
            Model = "Test Model",
            HomeLatitude = 36.9,
            HomeLongitude = 34.9,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Drones.Add(drone);
        await db.SaveChangesAsync();
        return drone;
    }

    /// <summary>Assigns the drones to the user (operator access).</summary>
    public async Task AssignAsync(TestUser user, params Drone[] drones)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.DroneAssignments.AddRange(drones.Select(drone => new DroneAssignment
        {
            UserId = user.Id,
            DroneId = drone.Id,
            AssignedAt = DateTimeOffset.UtcNow,
        }));
        await db.SaveChangesAsync();
    }

    /// <summary>An HTTP client carrying a bearer token obtained by logging in as <paramref name="user"/>.</summary>
    public async Task<HttpClient> CreateAuthenticatedClientAsync(TestUser user)
    {
        var client = Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(user));
        return client;
    }

    /// <summary>Logs in as <paramref name="user"/> and returns the access token.</summary>
    public async Task<string> LoginAsync(TestUser user)
    {
        using var client = Factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = Password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    /// <summary>
    /// A (not yet started) hub connection to the test server. The token goes in the <c>access_token</c> query
    /// string, as browser and React Native clients send it. Long polling, because the test server's HTTP handler
    /// does not carry WebSockets.
    /// </summary>
    public HubConnection CreateHubConnection(string? accessToken)
    {
        var url = new Uri(Factory.Server.BaseAddress, "hubs/fleet");
        if (accessToken is not null)
        {
            url = new Uri($"{url}?access_token={Uri.EscapeDataString(accessToken)}");
        }

        return new HubConnectionBuilder()
            .WithUrl(url, HttpTransportType.LongPolling, options =>
                options.HttpMessageHandlerFactory = _ => Factory.Server.CreateHandler())
            .Build();
    }

    /// <summary>The user entity for a test user, with a normalized email and the hashed shared password.</summary>
    private static User ToEntity(TestUser testUser)
    {
        var user = new User
        {
            Id = testUser.Id,
            Email = EmailNormalizer.Normalize(testUser.Email),
            DisplayName = testUser.DisplayName,
            PasswordHash = string.Empty,
            Role = testUser.Role,
            CreatedAt = DateTimeOffset.UtcNow,
        };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, Password);
        return user;
    }

    /// <summary>Disposes the API hosts, then the container.</summary>
    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        if (_baseFactory is not null)
        {
            await _baseFactory.DisposeAsync();
        }

        await _container.DisposeAsync();
    }
}
