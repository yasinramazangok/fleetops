using FleetOps.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace FleetOps.Api.Tests;

/// <summary>The EF model builds and produces the expected tables and indexes, without a database.</summary>
public sealed class AppDbContextModelTests(FleetOpsApiFactory factory, ITestOutputHelper output)
    : IClassFixture<FleetOpsApiFactory>
{
    [Fact]
    public void AppDbContext_model_builds()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Builds and validates the EF model and generates DDL without connecting to a database.
        var script = db.Database.GenerateCreateScript();
        output.WriteLine(script);

        Assert.Contains("CREATE TABLE drone_states", script);
        Assert.Contains("CREATE UNIQUE INDEX ix_telemetry_records_drone_id_message_id", script);
    }
}
