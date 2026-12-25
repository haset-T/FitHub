using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitHub.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTrainerPhotoUploads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApprovedFitnessPhotoPath",
                table: "TrainerProfiles",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ApprovedPhotoPath",
                table: "TrainerProfiles",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FitnessPhotoUrl",
                table: "TrainerProfiles",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingFitnessPhotoPath",
                table: "TrainerProfiles",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingFitnessPhotoStatus",
                table: "TrainerProfiles",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingPhotoPath",
                table: "TrainerProfiles",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingPhotoStatus",
                table: "TrainerProfiles",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApprovedFitnessPhotoPath",
                table: "TrainerProfiles");

            migrationBuilder.DropColumn(
                name: "ApprovedPhotoPath",
                table: "TrainerProfiles");

            migrationBuilder.DropColumn(
                name: "FitnessPhotoUrl",
                table: "TrainerProfiles");

            migrationBuilder.DropColumn(
                name: "PendingFitnessPhotoPath",
                table: "TrainerProfiles");

            migrationBuilder.DropColumn(
                name: "PendingFitnessPhotoStatus",
                table: "TrainerProfiles");

            migrationBuilder.DropColumn(
                name: "PendingPhotoPath",
                table: "TrainerProfiles");

            migrationBuilder.DropColumn(
                name: "PendingPhotoStatus",
                table: "TrainerProfiles");
        }
    }
}
