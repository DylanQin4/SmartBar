using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartBar.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CatalogV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsIngredient",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "IsSellable",
                table: "Products");

            migrationBuilder.RenameColumn(
                name: "VolumeInMl",
                table: "Products",
                newName: "BottleVolumeMl");

            migrationBuilder.RenameColumn(
                name: "Category",
                table: "Products",
                newName: "Type");

            migrationBuilder.AddColumn<string>(
                name: "Barcode",
                table: "Products",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "Products",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Products",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "PourBottlePrice",
                table: "Products",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PourBottlePriceCurrency",
                table: "Products",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Unit",
                table: "OrderLines",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "AppSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    NightStartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    NightEndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    TimeZoneId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    LastModified = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProductUnits",
                columns: table => new
                {
                    Unit = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuantityInBaseUnit = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    SellingPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    NightPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductUnits", x => new { x.ProductId, x.Unit });
                    table.ForeignKey(
                        name: "FK_ProductUnits_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // ── Existing rows (databases created before Catalog v2) ──────────────
            // Runs before the unique indexes and the category FK are created.

            // Old ProductCategory -> ProductType: Beverage 0, Alcohol 1, Cigarette 2, Snack 3 unchanged;
            // Dish 4 -> Snack 3, Damage 5 -> Penalty 6, Deposit 6 -> Deposit 5,
            // Grocery 7 -> Grocery 4, RawMaterial 8 -> Grocery 4.
            migrationBuilder.Sql("""
                UPDATE "Products" SET "Type" = CASE "Type"
                    WHEN 4 THEN 3 WHEN 5 THEN 6 WHEN 6 THEN 5 WHEN 7 THEN 4 WHEN 8 THEN 4
                    ELSE "Type" END;
                """);

            // Every product needs a category: existing ones go to "Uncategorized".
            migrationBuilder.Sql("""
                INSERT INTO "Categories" ("Id", "Name", "Created", "LastModified")
                SELECT gen_random_uuid(), 'Uncategorized', now(), now()
                WHERE EXISTS (SELECT 1 FROM "Products")
                  AND NOT EXISTS (SELECT 1 FROM "Categories" WHERE "Name" = 'Uncategorized');

                UPDATE "Products" SET "CategoryId" =
                    (SELECT "Id" FROM "Categories" WHERE "Name" = 'Uncategorized' ORDER BY "Created" LIMIT 1)
                WHERE "CategoryId" = '00000000-0000-0000-0000-000000000000';
                """);

            // Unique codes PRD-0001... in creation order.
            migrationBuilder.Sql("""
                UPDATE "Products" p SET "Code" = 'PRD-' || lpad(n.rn::text, 4, '0')
                FROM (SELECT "Id", row_number() OVER (ORDER BY "Created", "Id") AS rn FROM "Products") n
                WHERE p."Id" = n."Id";
                """);

            // Names become unique: suffix duplicates (all but the oldest) with " (2)", " (3)"...
            migrationBuilder.Sql("""
                UPDATE "Products" p SET "Name" = left(p."Name", 190) || ' (' || d.rn || ')'
                FROM (SELECT "Id", row_number() OVER (PARTITION BY "Name" ORDER BY "Created", "Id") AS rn FROM "Products") d
                WHERE p."Id" = d."Id" AND d.rn > 1;
                """);

            // Existing order lines were sold in the product's base unit.
            migrationBuilder.Sql("""
                UPDATE "OrderLines" l SET "Unit" = p."BaseUnit"
                FROM "Products" p WHERE p."Id" = l."ProductId";
                """);

            // Old conversions "1 <unit> = n <base unit>" become units, not sold until a price is set.
            migrationBuilder.Sql("""
                INSERT INTO "ProductUnits" ("ProductId", "Unit", "QuantityInBaseUnit")
                SELECT DISTINCT ON (c."ProductId", c."FromUnit") c."ProductId", c."FromUnit", c."Factor"
                FROM "ProductUnitConversions" c
                JOIN "Products" p ON p."Id" = c."ProductId"
                WHERE c."ToUnit" = p."BaseUnit" AND c."FromUnit" <> p."BaseUnit" AND c."Factor" > 1
                ORDER BY c."ProductId", c."FromUnit";
                """);

            migrationBuilder.DropTable(
                name: "ProductUnitConversions");

            migrationBuilder.InsertData(
                table: "AppSettings",
                columns: new[] { "Id", "Created", "CreatedBy", "LastModified", "LastModifiedBy", "NightEndTime", "NightStartTime", "TimeZoneId" },
                values: new object[] { new Guid("00000000-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, new TimeOnly(6, 0, 0), new TimeOnly(22, 0, 0), "Indian/Antananarivo" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_Barcode",
                table: "Products",
                column: "Barcode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId",
                table: "Products",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Code",
                table: "Products",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_Name",
                table: "Products",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_Type",
                table: "Products",
                column: "Type");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_Name",
                table: "Categories",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products");

            migrationBuilder.DropTable(
                name: "AppSettings");

            migrationBuilder.DropTable(
                name: "ProductUnits");

            migrationBuilder.DropIndex(
                name: "IX_Products_Barcode",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_CategoryId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_Code",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_Name",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_Type",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Categories_Name",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "Barcode",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "PourBottlePrice",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "PourBottlePriceCurrency",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Unit",
                table: "OrderLines");

            migrationBuilder.RenameColumn(
                name: "Type",
                table: "Products",
                newName: "Category");

            migrationBuilder.RenameColumn(
                name: "BottleVolumeMl",
                table: "Products",
                newName: "VolumeInMl");

            migrationBuilder.AddColumn<bool>(
                name: "IsIngredient",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSellable",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ProductUnitConversions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Factor = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    FromUnit = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToUnit = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductUnitConversions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductUnitConversions_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductUnitConversions_ProductId",
                table: "ProductUnitConversions",
                column: "ProductId");
        }
    }
}
