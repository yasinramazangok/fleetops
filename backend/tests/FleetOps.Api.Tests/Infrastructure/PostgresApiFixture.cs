using FleetOps.Api.Common;
using FleetOps.Api.Data;
using FleetOps.Api.Data.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace FleetOps.Api.Tests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<PostgresApiFixture>
{
    public const string Name = "Database";
}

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

        var hasher = new PasswordHasher<User>();
        foreach (var testUser in new[] { Admin, Operator })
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
            user.PasswordHash = hasher.HashPassword(user, Password);
            db.Users.Add(user);
        }

        await db.SaveChangesAsync();
    }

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
