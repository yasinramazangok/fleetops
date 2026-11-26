using FleetOps.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FleetOps.Api.Tests;

/// <summary>Test host that never migrates or seeds, so tests run without a database.</summary>
public sealed class FleetOpsApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(
            new Dictionary<string, string?> { [DatabaseInitializer.MigrateOnStartupKey] = "false" }));
}
