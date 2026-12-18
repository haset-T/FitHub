using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitHub.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentItemDiscountFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DiscountOfferId",
                table: "PaymentItems",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountPercentage",
                table: "PaymentItems",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "OriginalUnitPrice",
                table: "PaymentItems",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentItems_DiscountOfferId",
                table: "PaymentItems",
                column: "DiscountOfferId");

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentItems_DiscountOffers_DiscountOfferId",
                table: "PaymentItems",
                column: "DiscountOfferId",
                principalTable: "DiscountOffers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentItems_DiscountOffers_DiscountOfferId",
                table: "PaymentItems");

            migrationBuilder.DropIndex(
                name: "IX_PaymentItems_DiscountOfferId",
                table: "PaymentItems");

            migrationBuilder.DropColumn(
                name: "DiscountOfferId",
                table: "PaymentItems");

            migrationBuilder.DropColumn(
                name: "DiscountPercentage",
                table: "PaymentItems");

            migrationBuilder.DropColumn(
                name: "OriginalUnitPrice",
                table: "PaymentItems");
        }
    }
}
