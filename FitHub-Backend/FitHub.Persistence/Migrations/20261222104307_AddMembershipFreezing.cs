using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitHub.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMembershipFreezing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FreezeDaysAllowed",
                table: "MembershipPackages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FreezeDaysAllowed",
                table: "CustomerMemberships",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FreezeDaysUsed",
                table: "CustomerMemberships",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "CustomerMemberships",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateTable(
                name: "MembershipFreezes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerMembershipId = table.Column<int>(type: "int", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PlannedDays = table.Column<int>(type: "int", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ActualDaysUsed = table.Column<int>(type: "int", nullable: true),
                    UnfrozenAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    FrozenByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UnfrozenByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipFreezes", x => x.Id);
                    table.CheckConstraint("CK_MembershipFreezes_Dates", "[EndDate] > [StartDate]");
                    table.CheckConstraint("CK_MembershipFreezes_PlannedDays", "[PlannedDays] >= 3");
                    table.ForeignKey(
                        name: "FK_MembershipFreezes_CustomerMemberships_CustomerMembershipId",
                        column: x => x.CustomerMembershipId,
                        principalTable: "CustomerMemberships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipFreezes_CustomerMembershipId_UnfrozenAtUtc",
                table: "MembershipFreezes",
                columns: new[] { "CustomerMembershipId", "UnfrozenAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MembershipFreezes_StartDate",
                table: "MembershipFreezes",
                column: "StartDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MembershipFreezes");

            migrationBuilder.DropColumn(
                name: "FreezeDaysAllowed",
                table: "MembershipPackages");

            migrationBuilder.DropColumn(
                name: "FreezeDaysAllowed",
                table: "CustomerMemberships");

            migrationBuilder.DropColumn(
                name: "FreezeDaysUsed",
                table: "CustomerMemberships");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "CustomerMemberships");
        }
    }
}
