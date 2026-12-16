using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capstone.Core.Storage.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddMoneyAndDateOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Added by hand: due dates were stored with a time ("2026-12-11 00:00:00"), which DateOnly can't read.
            migrationBuilder.Sql("UPDATE Books SET DueDate = substr(DueDate, 1, 10) WHERE DueDate IS NOT NULL;");

            migrationBuilder.AlterColumn<decimal>(
                name: "Price",
                table: "Books",
                type: "TEXT",
                nullable: false,
                oldClrType: typeof(double),
                oldType: "REAL");

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "Books",
                type: "TEXT",
                nullable: false,
                defaultValue: "RON");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Currency",
                table: "Books");

            migrationBuilder.AlterColumn<double>(
                name: "Price",
                table: "Books",
                type: "REAL",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "TEXT");
        }
    }
}
