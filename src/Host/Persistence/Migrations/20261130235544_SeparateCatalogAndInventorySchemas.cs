using Microsoft.EntityFrameworkCore.Migrations;

namespace Nstech.Host.Persistence.Migrations;

public partial class SeparateCatalogAndInventorySchemas : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema("catalog");
        migrationBuilder.EnsureSchema("inventory");

        // PostgreSQL keeps the existing rows and foreign key when moving the tables.
        migrationBuilder.RenameTable(name: "products", schema: "ordering", newSchema: "catalog");
        migrationBuilder.RenameTable(name: "stocks", schema: "ordering", newSchema: "inventory");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameTable(name: "stocks", schema: "inventory", newSchema: "ordering");
        migrationBuilder.RenameTable(name: "products", schema: "catalog", newSchema: "ordering");
    }
}
