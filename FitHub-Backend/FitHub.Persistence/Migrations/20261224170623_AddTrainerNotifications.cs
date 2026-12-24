using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitHub.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTrainerNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TrainerNotifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TrainerProfileId = table.Column<int>(type: "int", nullable: false),
                    CustomerRecordId = table.Column<int>(type: "int", nullable: true),
                    TrainerAssignmentId = table.Column<int>(type: "int", nullable: true),
                    Type = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReadAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainerNotifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrainerNotifications_CustomerRecords_CustomerRecordId",
                        column: x => x.CustomerRecordId,
                        principalTable: "CustomerRecords",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TrainerNotifications_TrainerAssignments_TrainerAssignmentId",
                        column: x => x.TrainerAssignmentId,
                        principalTable: "TrainerAssignments",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TrainerNotifications_TrainerProfiles_TrainerProfileId",
                        column: x => x.TrainerProfileId,
                        principalTable: "TrainerProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TrainerNotifications_CustomerRecordId",
                table: "TrainerNotifications",
                column: "CustomerRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_TrainerNotifications_TrainerAssignmentId_Type",
                table: "TrainerNotifications",
                columns: new[] { "TrainerAssignmentId", "Type" },
                unique: true,
                filter: "[TrainerAssignmentId] IS NOT NULL AND [Type] = N'PeriodEndingSoon'");

            migrationBuilder.CreateIndex(
                name: "IX_TrainerNotifications_TrainerProfileId_IsRead_CreatedAtUtc",
                table: "TrainerNotifications",
                columns: new[] { "TrainerProfileId", "IsRead", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TrainerNotifications");
        }
    }
}
