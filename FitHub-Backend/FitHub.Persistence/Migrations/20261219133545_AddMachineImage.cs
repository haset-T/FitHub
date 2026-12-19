using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitHub.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMachineImage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ImageContentType",
                table: "Machines",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ImageFileName",
                table: "Machines",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ImageSizeBytes",
                table: "Machines",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ImageContentType",
                table: "Machines");

            migrationBuilder.DropColumn(
                name: "ImageFileName",
                table: "Machines");

            migrationBuilder.DropColumn(
                name: "ImageSizeBytes",
                table: "Machines");
        }
    }
}
