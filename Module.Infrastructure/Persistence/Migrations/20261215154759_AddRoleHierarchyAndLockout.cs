using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Module.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleHierarchyAndLockout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FAILED_LOGIN_COUNT",
                table: "USERS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "LOCKOUT_UNTIL",
                table: "USERS",
                type: "TIMESTAMP(7)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FAILED_LOGIN_COUNT",
                table: "USERS");

            migrationBuilder.DropColumn(
                name: "LOCKOUT_UNTIL",
                table: "USERS");
        }
    }
}
