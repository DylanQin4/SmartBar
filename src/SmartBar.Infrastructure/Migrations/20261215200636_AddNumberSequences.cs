using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartBar.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddNumberSequences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "OrderNumbers");

            migrationBuilder.CreateSequence(
                name: "ProductCodes");

            // Existing databases: continue after the highest number already used
            // (codes were previously computed as max + 1 in the application).
            migrationBuilder.Sql("""
                SELECT setval('"OrderNumbers"',
                    COALESCE((SELECT MAX(CAST(substring("Number" FROM 5) AS bigint))
                              FROM "Orders" WHERE "Number" ~ '^CMD-[0-9]+$'), 0) + 1, false);
                SELECT setval('"ProductCodes"',
                    COALESCE((SELECT MAX(CAST(substring("Code" FROM 5) AS bigint))
                              FROM "Products" WHERE "Code" ~ '^PRD-[0-9]+$'), 0) + 1, false);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropSequence(
                name: "OrderNumbers");

            migrationBuilder.DropSequence(
                name: "ProductCodes");
        }
    }
}
