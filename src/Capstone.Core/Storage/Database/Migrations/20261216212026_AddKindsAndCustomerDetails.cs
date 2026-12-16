using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Capstone.Core.Storage.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddKindsAndCustomerDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Written by hand: the old kinds only said whether a book was out, which CustomerId says too.
            migrationBuilder.Sql("UPDATE Books SET Kind = 'Novel' WHERE Kind IN ('AvailableBook', 'BorrowedBook')");
            migrationBuilder.Sql("UPDATE Books SET DueDate = NULL WHERE CustomerId IS NULL");

            migrationBuilder.DropColumn(
                name: "BorrowerId",
                table: "Books");

            migrationBuilder.AddColumn<DateOnly>(
                name: "MemberSince",
                table: "Customers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                table: "Customers",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MemberSince",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "Phone",
                table: "Customers");

            migrationBuilder.AddColumn<string>(
                name: "BorrowerId",
                table: "Books",
                type: "TEXT",
                nullable: true);
        }
    }
}
