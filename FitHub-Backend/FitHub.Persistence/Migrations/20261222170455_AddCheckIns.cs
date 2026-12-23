using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitHub.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCheckIns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CheckIns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerRecordId = table.Column<int>(type: "int", nullable: false),
                    CheckInDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CheckedInAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SourceType = table.Column<int>(type: "int", nullable: false),
                    CustomerMembershipId = table.Column<int>(type: "int", nullable: true),
                    DailyPassId = table.Column<int>(type: "int", nullable: true),
                    Method = table.Column<int>(type: "int", nullable: false),
                    TrainerProfileId = table.Column<int>(type: "int", nullable: true),
                    IsTrainingSession = table.Column<bool>(type: "bit", nullable: false),
                    CheckedInByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UndoneAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UndoneByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UndoReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckIns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CheckIns_CustomerMemberships_CustomerMembershipId",
                        column: x => x.CustomerMembershipId,
                        principalTable: "CustomerMemberships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CheckIns_CustomerRecords_CustomerRecordId",
                        column: x => x.CustomerRecordId,
                        principalTable: "CustomerRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CheckIns_DailyPasses_DailyPassId",
                        column: x => x.DailyPassId,
                        principalTable: "DailyPasses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CheckIns_TrainerProfiles_TrainerProfileId",
                        column: x => x.TrainerProfileId,
                        principalTable: "TrainerProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CheckIns_CheckInDate",
                table: "CheckIns",
                column: "CheckInDate");

            migrationBuilder.CreateIndex(
                name: "IX_CheckIns_CustomerMembershipId",
                table: "CheckIns",
                column: "CustomerMembershipId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckIns_CustomerRecordId_CheckInDate",
                table: "CheckIns",
                columns: new[] { "CustomerRecordId", "CheckInDate" },
                unique: true,
                filter: "[UndoneAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CheckIns_DailyPassId",
                table: "CheckIns",
                column: "DailyPassId");

            migrationBuilder.CreateIndex(
                name: "IX_CheckIns_TrainerProfileId",
                table: "CheckIns",
                column: "TrainerProfileId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CheckIns");
        }
    }
}
