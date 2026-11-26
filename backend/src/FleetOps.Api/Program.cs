using FleetOps.Api.Common;
using FleetOps.Api.Data;
using FleetOps.Api.Features.Auth;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.AddDbContext<AppDbContext>((services, options) => options
    .UseNpgsql(services.GetRequiredService<IConfiguration>().GetConnectionString("FleetOps"))
    .UseSnakeCaseNamingConvention());

var app = builder.Build();

app.ValidateStartupConfiguration();
await app.InitializeDatabaseAsync();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

await app.RunAsync();

public partial class Program;
