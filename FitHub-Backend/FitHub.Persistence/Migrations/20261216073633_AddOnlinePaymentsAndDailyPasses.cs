using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitHub.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOnlinePaymentsAndDailyPasses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payments_CustomerMembershipId",
                table: "Payments");

            migrationBuilder.AlterColumn<string>(
                name: "ReceivedByUserId",
                table: "Payments",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AlterColumn<DateTime>(
                name: "PaidAtUtc",
                table: "Payments",
                type: "datetime2",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AlterColumn<int>(
                name: "CustomerMembershipId",
                table: "Payments",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAtUtc",
                table: "Payments",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "Payments",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "CustomerRecordId",
                table: "Payments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Payments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "TxRef",
                table: "Payments",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
            migrationBuilder.Sql("UPDATE p SET p.CustomerRecordId = cm.CustomerRecordId, p.Status = 1, p.Currency = 'ETB', p.CreatedAtUtc = ISNULL(p.PaidAtUtc, SYSUTCDATETIME()) FROM Payments p INNER JOIN CustomerMemberships cm ON cm.Id = p.CustomerMembershipId");


            migrationBuilder.CreateTable(
                name: "DailyPasses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CustomerRecordId = table.Column<int>(type: "int", nullable: false),
                    PaymentId = table.Column<int>(type: "int", nullable: false),
                    PassDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyPasses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DailyPasses_CustomerRecords_CustomerRecordId",
                        column: x => x.CustomerRecordId,
                        principalTable: "CustomerRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DailyPasses_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PaymentId = table.Column<int>(type: "int", nullable: false),
                    ItemType = table.Column<int>(type: "int", nullable: false),
                    MembershipPackageId = table.Column<int>(type: "int", nullable: true),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DailyPassDatesCsv = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    LineTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentItems_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CustomerMembershipId",
                table: "Payments",
                column: "CustomerMembershipId",
                unique: true,
                filter: "[CustomerMembershipId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CustomerRecordId",
                table: "Payments",
                column: "CustomerRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_TxRef",
                table: "Payments",
                column: "TxRef",
                unique: true,
                filter: "[TxRef] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DailyPasses_CustomerRecordId_PassDate",
                table: "DailyPasses",
                columns: new[] { "CustomerRecordId", "PassDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DailyPasses_PaymentId",
                table: "DailyPasses",
                column: "PaymentId");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentItems_PaymentId",
                table: "PaymentItems",
                column: "PaymentId");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_CustomerRecords_CustomerRecordId",
                table: "Payments",
                column: "CustomerRecordId",
                principalTable: "CustomerRecords",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_CustomerRecords_CustomerRecordId",
                table: "Payments");

            migrationBuilder.DropTable(
                name: "DailyPasses");

            migrationBuilder.DropTable(
                name: "PaymentItems");

            migrationBuilder.DropIndex(
                name: "IX_Payments_CustomerMembershipId",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_CustomerRecordId",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_TxRef",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "CreatedAtUtc",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "CustomerRecordId",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "TxRef",
                table: "Payments");

            migrationBuilder.AlterColumn<string>(
                name: "ReceivedByUserId",
                table: "Payments",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.AlterColumn<DateTime>(
                name: "PaidAtUtc",
                table: "Payments",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CustomerMembershipId",
                table: "Payments",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CustomerMembershipId",
                table: "Payments",
                column: "CustomerMembershipId");
        }
    }
}

