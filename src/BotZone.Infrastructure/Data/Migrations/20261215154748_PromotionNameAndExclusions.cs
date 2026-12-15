using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BotZone.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PromotionNameAndExclusions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "name",
                table: "promotions",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "excluded",
                table: "promotion_targets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddCheckConstraint(
                name: "promotions_name_check",
                table: "promotions",
                sql: "char_length(name) <= 120");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "promotions_name_check",
                table: "promotions");

            migrationBuilder.DropColumn(
                name: "name",
                table: "promotions");

            migrationBuilder.DropColumn(
                name: "excluded",
                table: "promotion_targets");
        }
    }
}
