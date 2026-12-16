using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BotZone.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PromotionNewCustomersOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "new_customers_only",
                table: "promotions",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "new_customers_only",
                table: "promotions");
        }
    }
}
