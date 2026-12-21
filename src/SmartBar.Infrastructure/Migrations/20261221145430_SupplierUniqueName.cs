using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartBar.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SupplierUniqueName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Names were neither unique nor trimmed: make existing ones fit the new index ("Star", "Star (2)"...).
            migrationBuilder.Sql("""UPDATE "Suppliers" SET "Name" = btrim("Name") WHERE "Name" <> btrim("Name");""");
            migrationBuilder.Sql("""
                UPDATE "Suppliers" AS s
                SET "Name" = left(d."Name", 190) || ' (' || d.rank || ')'
                FROM (
                    SELECT "Id", "Name", row_number() OVER (PARTITION BY "Name" ORDER BY "Created", "Id") AS rank
                    FROM "Suppliers"
                ) AS d
                WHERE s."Id" = d."Id" AND d.rank > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_Name",
                table: "Suppliers",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Suppliers_Name",
                table: "Suppliers");
        }
    }
}
