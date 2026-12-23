using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitHub.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTrainerPeriodEndDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "PeriodEndDate",
                table: "TrainerAssignments",
                type: "date",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_TrainerAssignments_PeriodEndDate",
                table: "TrainerAssignments",
                sql: "[PeriodEndDate] IS NULL OR [PeriodEndDate] >= [StartDate]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TrainerAssignments_PeriodEndDate",
                table: "TrainerAssignments");

            migrationBuilder.DropColumn(
                name: "PeriodEndDate",
                table: "TrainerAssignments");
        }
    }
}
