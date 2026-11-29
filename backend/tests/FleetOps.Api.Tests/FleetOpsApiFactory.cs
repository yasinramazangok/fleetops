using FleetOps.Api.Data;
using FleetOps.Api.Features.Connectivity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FleetOps.Api.Tests;

/// <summary>
/// Test host that never migrates or seeds, so tests run without a database.
/// The connectivity timer is removed: it would change shared state rows on the real clock;
/// tests call <see cref="ConnectivityService.RunOnceAsync"/> directly instead.
/// </summary>
public sealed class FleetOpsApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Turns migrate-on-startup off and removes the <see cref="ConnectivityMonitor"/> hosted service.</summary>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(
            new Dictionary<string, string?> { [DatabaseInitializer.MigrateOnStartupKey] = "false" }));

        builder.ConfigureTestServices(services =>
        {
            var monitor = services.Single(d =>
                d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(ConnectivityMonitor));
            services.Remove(monitor);
        });
    }
}
