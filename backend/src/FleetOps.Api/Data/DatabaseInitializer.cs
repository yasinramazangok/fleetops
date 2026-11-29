using Microsoft.EntityFrameworkCore;

namespace FleetOps.Api.Data;

/// <summary>Development-only migration and seed at startup.</summary>
public static class DatabaseInitializer
{
    public const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    /// <summary>
    /// Applies migrations and seeds demo data when <c>Database:MigrateOnStartup</c> is true.
    /// Allowed only in Development.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        if (!app.Configuration.GetValue<bool>(MigrateOnStartupKey))
        {
            return;
        }

        if (!app.Environment.IsDevelopment())
        {
            throw new InvalidOperationException($"{MigrateOnStartupKey} is only allowed in Development.");
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.MigrateAsync(cancellationToken);
        app.Logger.LogInformation("Database migrations checked and applied if pending.");

        var seeded = await DevelopmentSeeder.SeedAsync(db, cancellationToken);
        app.Logger.LogInformation(seeded
            ? "Development seed data applied."
            : "Development seed skipped: users already exist.");
    }
}
