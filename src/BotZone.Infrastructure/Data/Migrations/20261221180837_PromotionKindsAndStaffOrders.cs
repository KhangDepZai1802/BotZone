using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BotZone.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PromotionKindsAndStaffOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "kind",
                table: "promotions",
                type: "text",
                nullable: false,
                defaultValue: "voucher");

            migrationBuilder.AddColumn<string>(
                name: "placed_by_staff_id",
                table: "orders",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "promotion_tiers",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    promotion_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    min_purchase_vnd = table.Column<long>(type: "bigint", nullable: false),
                    value = table.Column<long>(type: "bigint", nullable: false),
                    max_discount_vnd = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("promotion_tiers_pkey", x => x.id);
                    table.CheckConstraint("promotion_tiers_amounts_check", "min_purchase_vnd > 0 AND value > 0 AND (max_discount_vnd IS NULL OR max_discount_vnd > 0)");
                    table.ForeignKey(
                        name: "promotion_tiers_promotion_version_id_fkey",
                        column: x => x.promotion_version_id,
                        principalTable: "promotion_versions",
                        principalColumn: "id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "promotions_kind_check",
                table: "promotions",
                sql: "kind IN ('voucher','order','product')");

            migrationBuilder.CreateIndex(
                name: "IX_orders_placed_by_staff_id",
                table: "orders",
                column: "placed_by_staff_id");

            migrationBuilder.CreateIndex(
                name: "promotion_tiers_version_min_key",
                table: "promotion_tiers",
                columns: new[] { "promotion_version_id", "min_purchase_vnd" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "orders_placed_by_staff_id_fkey",
                table: "orders",
                column: "placed_by_staff_id",
                principalTable: "staff_profiles",
                principalColumn: "user_id");

            // A version somebody already used keeps its steps, the same rule its targets follow.
            migrationBuilder.Sql("CREATE TRIGGER promotion_tier_guard BEFORE INSERT OR UPDATE OR DELETE ON promotion_tiers FOR EACH ROW EXECUTE FUNCTION guard_promotion_target();");
            migrationBuilder.Sql("DO $$ BEGIN IF EXISTS(SELECT 1 FROM pg_roles WHERE rolname='botzone_app') THEN GRANT SELECT,INSERT,UPDATE,DELETE ON promotion_tiers TO botzone_app; END IF; END $$;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "orders_placed_by_staff_id_fkey",
                table: "orders");

            migrationBuilder.DropTable(
                name: "promotion_tiers");

            migrationBuilder.DropCheckConstraint(
                name: "promotions_kind_check",
                table: "promotions");

            migrationBuilder.DropIndex(
                name: "IX_orders_placed_by_staff_id",
                table: "orders");

            migrationBuilder.DropColumn(
                name: "kind",
                table: "promotions");

            migrationBuilder.DropColumn(
                name: "placed_by_staff_id",
                table: "orders");
        }
    }
}
