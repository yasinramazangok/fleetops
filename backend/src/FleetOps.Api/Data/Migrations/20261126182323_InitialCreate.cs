using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FleetOps.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "drones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    serial_number = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    model = table.Column<string>(type: "text", nullable: false),
                    home_latitude = table.Column<double>(type: "double precision", nullable: false),
                    home_longitude = table.Column<double>(type: "double precision", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_drones", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "text", nullable: false),
                    display_name = table.Column<string>(type: "text", nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    role = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "flights",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    drone_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_flights", x => x.id);
                    table.ForeignKey(
                        name: "fk_flights_drones_drone_id",
                        column: x => x.drone_id,
                        principalTable: "drones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "drone_assignments",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    drone_id = table.Column<Guid>(type: "uuid", nullable: false),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_drone_assignments", x => new { x.user_id, x.drone_id });
                    table.ForeignKey(
                        name: "fk_drone_assignments_drones_drone_id",
                        column: x => x.drone_id,
                        principalTable: "drones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_drone_assignments_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "drone_states",
                columns: table => new
                {
                    drone_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    operational_status = table.Column<string>(type: "text", nullable: false),
                    connectivity_status = table.Column<string>(type: "text", nullable: false),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
                    altitude_m = table.Column<double>(type: "double precision", nullable: false),
                    speed_mps = table.Column<double>(type: "double precision", nullable: false),
                    heading_deg = table.Column<double>(type: "double precision", nullable: false),
                    battery_pct = table.Column<int>(type: "integer", nullable: false),
                    last_telemetry_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    current_flight_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_drone_states", x => x.drone_id);
                    table.ForeignKey(
                        name: "fk_drone_states_drones_drone_id",
                        column: x => x.drone_id,
                        principalTable: "drones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_drone_states_flights_current_flight_id",
                        column: x => x.current_flight_id,
                        principalTable: "flights",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "telemetry_records",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    drone_id = table.Column<Guid>(type: "uuid", nullable: false),
                    flight_id = table.Column<Guid>(type: "uuid", nullable: true),
                    message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    latitude = table.Column<double>(type: "double precision", nullable: false),
                    longitude = table.Column<double>(type: "double precision", nullable: false),
                    altitude_m = table.Column<double>(type: "double precision", nullable: false),
                    speed_mps = table.Column<double>(type: "double precision", nullable: false),
                    heading_deg = table.Column<double>(type: "double precision", nullable: false),
                    battery_pct = table.Column<int>(type: "integer", nullable: false),
                    operational_status = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_telemetry_records", x => x.id);
                    table.ForeignKey(
                        name: "fk_telemetry_records_drones_drone_id",
                        column: x => x.drone_id,
                        principalTable: "drones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_telemetry_records_flights_flight_id",
                        column: x => x.flight_id,
                        principalTable: "flights",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_drone_assignments_drone_id",
                table: "drone_assignments",
                column: "drone_id");

            migrationBuilder.CreateIndex(
                name: "ix_drone_states_current_flight_id",
                table: "drone_states",
                column: "current_flight_id");

            migrationBuilder.CreateIndex(
                name: "ix_drones_serial_number",
                table: "drones",
                column: "serial_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_flights_drone_id",
                table: "flights",
                column: "drone_id");

            migrationBuilder.CreateIndex(
                name: "ix_telemetry_records_drone_id_message_id",
                table: "telemetry_records",
                columns: new[] { "drone_id", "message_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_telemetry_records_drone_id_recorded_at",
                table: "telemetry_records",
                columns: new[] { "drone_id", "recorded_at" });

            migrationBuilder.CreateIndex(
                name: "ix_telemetry_records_flight_id",
                table: "telemetry_records",
                column: "flight_id");

            migrationBuilder.CreateIndex(
                name: "ix_users_email",
                table: "users",
                column: "email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "drone_assignments");

            migrationBuilder.DropTable(
                name: "drone_states");

            migrationBuilder.DropTable(
                name: "telemetry_records");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "flights");

            migrationBuilder.DropTable(
                name: "drones");
        }
    }
}
