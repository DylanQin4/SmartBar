using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartBar.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SeedWalkInSupplier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Idempotent: databases created before this migration may already contain the
            // walk-in supplier (it used to be inserted by the development-only seeder).
            migrationBuilder.Sql("""
                INSERT INTO "Suppliers" ("Id", "Name", "Phone", "IsActive", "Created", "CreatedBy", "LastModified", "LastModifiedBy")
                VALUES ('00000000-0000-0000-0000-000000000001', 'Walk-in', NULL, TRUE,
                        '2026-01-01T00:00:00Z', NULL, '2026-01-01T00:00:00Z', NULL)
                ON CONFLICT ("Id") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Suppliers",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000001"));
        }
    }
}
