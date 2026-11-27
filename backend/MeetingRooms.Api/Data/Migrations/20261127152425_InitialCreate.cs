using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MeetingRooms.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261127152425_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

        migrationBuilder.CreateTable(
            name: "rooms",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                capacity = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_rooms", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "bookings",
            columns: table => new
            {
                id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                room_id = table.Column<int>(type: "integer", nullable: false),
                booker_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                end_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                cancelled_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_bookings", x => x.id);
                table.CheckConstraint("bookings_end_after_start", "end_utc > start_utc");
                table.ForeignKey(
                    name: "FK_bookings_rooms_room_id",
                    column: x => x.room_id,
                    principalTable: "rooms",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            table: "rooms",
            columns: new[] { "id", "capacity", "name" },
            values: new object[,]
            {
                { 1, 4, "Room A" },
                { 2, 8, "Room B" },
                { 3, 12, "Room C" }
            });

        migrationBuilder.CreateIndex(
            name: "IX_bookings_room_id_start_utc",
            table: "bookings",
            columns: new[] { "room_id", "start_utc" });

        migrationBuilder.CreateIndex(
            name: "IX_rooms_name",
            table: "rooms",
            column: "name",
            unique: true);

        // EF Core cannot model exclusion constraints. '[)' makes ranges half-open so
        // adjacent bookings (10:00-11:00, 11:00-12:00) do not overlap.
        migrationBuilder.Sql("""
            ALTER TABLE bookings ADD CONSTRAINT bookings_no_overlap
            EXCLUDE USING gist (
                room_id WITH =,
                tstzrange(start_utc, end_utc, '[)') WITH &&
            ) WHERE (cancelled_at_utc IS NULL);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "bookings");

        migrationBuilder.DropTable(
            name: "rooms");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,");
    }
}
