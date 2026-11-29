using FleetOps.Api.Common;
using FleetOps.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Api.Data;

/// <summary>
/// Demo data for Development: users, drones and assignments.
/// No drone states are seeded — a drone has no state until its first telemetry arrives.
/// </summary>
public static class DevelopmentSeeder
{
    // Demo credential, documented in the README. Not a secret.
    private const string DemoPassword = "FleetOps123!";
    // Generic agricultural models; no real manufacturer names.
    private const string SprayingModel = "Tarım İHA – İlaçlama";
    private const string MappingModel = "Tarım İHA – Haritalama";

    /// <summary>Seeds an admin, two operators, five drones and the operator assignments, once, into an empty database.</summary>
    /// <returns><c>true</c> if data was seeded; <c>false</c> if users already existed.</returns>
    public static async Task<bool> SeedAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        if (await db.Users.AnyAsync(cancellationToken))
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        var hasher = new PasswordHasher<User>();

        // A user with a normalized email and the hashed demo password.
        User CreateUser(string email, string displayName, UserRole role)
        {
            var user = new User
            {
                Id = Guid.CreateVersion7(),
                Email = EmailNormalizer.Normalize(email),
                DisplayName = displayName,
                PasswordHash = string.Empty,
                Role = role,
                CreatedAt = now,
            };
            user.PasswordHash = hasher.HashPassword(user, DemoPassword);
            return user;
        }

        // A registered drone with its home point; it has no state until its first telemetry.
        Drone CreateDrone(string serialNumber, string name, string model, double homeLatitude, double homeLongitude) => new()
        {
            Id = Guid.CreateVersion7(),
            SerialNumber = serialNumber,
            Name = name,
            Model = model,
            HomeLatitude = homeLatitude,
            HomeLongitude = homeLongitude,
            CreatedAt = now,
        };

        // Gives an operator access to a drone (the access rule, ADR-008).
        DroneAssignment Assign(User user, Drone drone) => new()
        {
            UserId = user.Id,
            DroneId = drone.Id,
            AssignedAt = now,
        };

        var admin = CreateUser("admin@fleetops.local", "Fleet Admin", UserRole.Admin);
        var operator1 = CreateUser("operator1@fleetops.local", "Operator One", UserRole.Operator);
        var operator2 = CreateUser("operator2@fleetops.local", "Operator Two", UserRole.Operator);

        // Farmland around 36.90N 34.90E; home points roughly 350–390 m apart.
        // UAV-05 sits ~390 m north of UAV-03/04; the simulator lets it join late (a newly registered drone).
        var drone1 = CreateDrone("FO-UAV-0001", "UAV-01", SprayingModel, 36.9000, 34.9000);
        var drone2 = CreateDrone("FO-UAV-0002", "UAV-02", MappingModel, 36.9000, 34.9040);
        var drone3 = CreateDrone("FO-UAV-0003", "UAV-03", SprayingModel, 36.9035, 34.9000);
        var drone4 = CreateDrone("FO-UAV-0004", "UAV-04", MappingModel, 36.9035, 34.9040);
        var drone5 = CreateDrone("FO-UAV-0005", "UAV-05", SprayingModel, 36.9070, 34.9020);

        db.Users.AddRange(admin, operator1, operator2);
        db.Drones.AddRange(drone1, drone2, drone3, drone4, drone5);
        db.DroneAssignments.AddRange(
            Assign(operator1, drone1),
            Assign(operator1, drone2),
            Assign(operator1, drone5),
            Assign(operator2, drone3),
            Assign(operator2, drone4));

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
