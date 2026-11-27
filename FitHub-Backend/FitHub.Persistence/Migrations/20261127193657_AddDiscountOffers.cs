using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitHub.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDiscountOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DiscountOffers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountOffers", x => x.Id);
                    table.CheckConstraint("CK_DiscountOffers_Dates", "[EndDate] >= [StartDate]");
                });

            migrationBuilder.CreateTable(
                name: "DiscountOfferPackages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DiscountOfferId = table.Column<int>(type: "int", nullable: false),
                    MembershipPackageId = table.Column<int>(type: "int", nullable: false),
                    Percentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscountOfferPackages", x => x.Id);
                    table.CheckConstraint("CK_DiscountOfferPackages_Percentage", "[Percentage] > 0 AND [Percentage] < 100");
                    table.ForeignKey(
                        name: "FK_DiscountOfferPackages_DiscountOffers_DiscountOfferId",
                        column: x => x.DiscountOfferId,
                        principalTable: "DiscountOffers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DiscountOfferPackages_MembershipPackages_MembershipPackageId",
                        column: x => x.MembershipPackageId,
                        principalTable: "MembershipPackages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DiscountOfferPackages_DiscountOfferId_MembershipPackageId",
                table: "DiscountOfferPackages",
                columns: new[] { "DiscountOfferId", "MembershipPackageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DiscountOfferPackages_MembershipPackageId",
                table: "DiscountOfferPackages",
                column: "MembershipPackageId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DiscountOfferPackages");

            migrationBuilder.DropTable(
                name: "DiscountOffers");
        }
    }
}
