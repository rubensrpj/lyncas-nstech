using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Nstech.Host.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerDirectoryAndProductArchiving : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "customers");

            migrationBuilder.AddColumn<bool>(
                name: "is_archived",
                schema: "catalog",
                table: "products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "customers",
                schema: "customers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_customers", x => x.id);
                });

            migrationBuilder.Sql("""
                LOCK TABLE identity.users, ordering.orders IN SHARE ROW EXCLUSIVE MODE;
                INSERT INTO customers.customers (id, name)
                SELECT customer_id, min(username) FROM identity.users
                WHERE customer_id IS NOT NULL GROUP BY customer_id;

                INSERT INTO customers.customers (id, name)
                SELECT DISTINCT customer_id, 'Cliente ' || customer_id::text FROM ordering.orders
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO customers.customers (id, name) VALUES
                    ('c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6a1', 'Cliente A'),
                    ('c7d3f500-1cc0-4c3a-88f2-3a0acdc2e6b2', 'Cliente B')
                ON CONFLICT (id) DO NOTHING;
                """);
            migrationBuilder.CreateIndex(name: "ix_users_customer_id", schema: "identity", table: "users", column: "customer_id");
            migrationBuilder.AddForeignKey(name: "fk_users_customers_customer_id", schema: "identity", table: "users",
                column: "customer_id", principalSchema: "customers", principalTable: "customers", principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.AddForeignKey(name: "fk_orders_customers_customer_id", schema: "ordering", table: "orders",
                column: "customer_id", principalSchema: "customers", principalTable: "customers", principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "fk_users_customers_customer_id", schema: "identity", table: "users");
            migrationBuilder.DropForeignKey(name: "fk_orders_customers_customer_id", schema: "ordering", table: "orders");
            migrationBuilder.DropIndex(name: "ix_users_customer_id", schema: "identity", table: "users");
            migrationBuilder.DropTable(
                name: "customers",
                schema: "customers");

            migrationBuilder.DropColumn(
                name: "is_archived",
                schema: "catalog",
                table: "products");
        }
    }
}
