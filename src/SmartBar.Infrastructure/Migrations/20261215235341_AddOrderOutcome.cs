using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartBar.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOrderOutcome : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Outcome",
                table: "Orders",
                type: "integer",
                nullable: true);

            // Orders closed before this migration: Paid (0) when nothing is owed, otherwise Credit (1).
            migrationBuilder.Sql(
                """
                UPDATE "Orders"
                SET "Outcome" = CASE WHEN "TotalNet" - "PaidAmount" > 0 THEN 1 ELSE 0 END
                WHERE "Status" = 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Outcome",
                table: "Orders");
        }
    }
}
