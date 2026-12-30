using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Module.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "CREATED_BY_ID",
                table: "USERS",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "DELETED_BY_ID",
                table: "USERS",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "UPDATED_BY_ID",
                table: "USERS",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CREATED_BY_ID",
                table: "UPLOADS",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "DELETED_BY_ID",
                table: "UPLOADS",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "UPDATED_BY_ID",
                table: "UPLOADS",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CREATED_BY_ID",
                table: "ROLES",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "DELETED_BY_ID",
                table: "ROLES",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "UPDATED_BY_ID",
                table: "ROLES",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_USERS_CREATED_BY_ID",
                table: "USERS",
                column: "CREATED_BY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_DELETED_BY_ID",
                table: "USERS",
                column: "DELETED_BY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_UPDATED_BY_ID",
                table: "USERS",
                column: "UPDATED_BY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_UPLOADS_CREATED_BY_ID",
                table: "UPLOADS",
                column: "CREATED_BY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_UPLOADS_DELETED_BY_ID",
                table: "UPLOADS",
                column: "DELETED_BY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_UPLOADS_UPDATED_BY_ID",
                table: "UPLOADS",
                column: "UPDATED_BY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_CREATED_BY_ID",
                table: "ROLES",
                column: "CREATED_BY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_DELETED_BY_ID",
                table: "ROLES",
                column: "DELETED_BY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ROLES_UPDATED_BY_ID",
                table: "ROLES",
                column: "UPDATED_BY_ID");

            migrationBuilder.AddForeignKey(
                name: "FK_ROLES_USERS_CREATED_BY_ID",
                table: "ROLES",
                column: "CREATED_BY_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLES_USERS_DELETED_BY_ID",
                table: "ROLES",
                column: "DELETED_BY_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ROLES_USERS_UPDATED_BY_ID",
                table: "ROLES",
                column: "UPDATED_BY_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_UPLOADS_USERS_CREATED_BY_ID",
                table: "UPLOADS",
                column: "CREATED_BY_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_UPLOADS_USERS_DELETED_BY_ID",
                table: "UPLOADS",
                column: "DELETED_BY_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_UPLOADS_USERS_UPDATED_BY_ID",
                table: "UPLOADS",
                column: "UPDATED_BY_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_USERS_USERS_CREATED_BY_ID",
                table: "USERS",
                column: "CREATED_BY_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_USERS_USERS_DELETED_BY_ID",
                table: "USERS",
                column: "DELETED_BY_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_USERS_USERS_UPDATED_BY_ID",
                table: "USERS",
                column: "UPDATED_BY_ID",
                principalTable: "USERS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ROLES_USERS_CREATED_BY_ID",
                table: "ROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLES_USERS_DELETED_BY_ID",
                table: "ROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_ROLES_USERS_UPDATED_BY_ID",
                table: "ROLES");

            migrationBuilder.DropForeignKey(
                name: "FK_UPLOADS_USERS_CREATED_BY_ID",
                table: "UPLOADS");

            migrationBuilder.DropForeignKey(
                name: "FK_UPLOADS_USERS_DELETED_BY_ID",
                table: "UPLOADS");

            migrationBuilder.DropForeignKey(
                name: "FK_UPLOADS_USERS_UPDATED_BY_ID",
                table: "UPLOADS");

            migrationBuilder.DropForeignKey(
                name: "FK_USERS_USERS_CREATED_BY_ID",
                table: "USERS");

            migrationBuilder.DropForeignKey(
                name: "FK_USERS_USERS_DELETED_BY_ID",
                table: "USERS");

            migrationBuilder.DropForeignKey(
                name: "FK_USERS_USERS_UPDATED_BY_ID",
                table: "USERS");

            migrationBuilder.DropIndex(
                name: "IX_USERS_CREATED_BY_ID",
                table: "USERS");

            migrationBuilder.DropIndex(
                name: "IX_USERS_DELETED_BY_ID",
                table: "USERS");

            migrationBuilder.DropIndex(
                name: "IX_USERS_UPDATED_BY_ID",
                table: "USERS");

            migrationBuilder.DropIndex(
                name: "IX_UPLOADS_CREATED_BY_ID",
                table: "UPLOADS");

            migrationBuilder.DropIndex(
                name: "IX_UPLOADS_DELETED_BY_ID",
                table: "UPLOADS");

            migrationBuilder.DropIndex(
                name: "IX_UPLOADS_UPDATED_BY_ID",
                table: "UPLOADS");

            migrationBuilder.DropIndex(
                name: "IX_ROLES_CREATED_BY_ID",
                table: "ROLES");

            migrationBuilder.DropIndex(
                name: "IX_ROLES_DELETED_BY_ID",
                table: "ROLES");

            migrationBuilder.DropIndex(
                name: "IX_ROLES_UPDATED_BY_ID",
                table: "ROLES");

            migrationBuilder.DropColumn(
                name: "CREATED_BY_ID",
                table: "USERS");

            migrationBuilder.DropColumn(
                name: "DELETED_BY_ID",
                table: "USERS");

            migrationBuilder.DropColumn(
                name: "UPDATED_BY_ID",
                table: "USERS");

            migrationBuilder.DropColumn(
                name: "CREATED_BY_ID",
                table: "UPLOADS");

            migrationBuilder.DropColumn(
                name: "DELETED_BY_ID",
                table: "UPLOADS");

            migrationBuilder.DropColumn(
                name: "UPDATED_BY_ID",
                table: "UPLOADS");

            migrationBuilder.DropColumn(
                name: "CREATED_BY_ID",
                table: "ROLES");

            migrationBuilder.DropColumn(
                name: "DELETED_BY_ID",
                table: "ROLES");

            migrationBuilder.DropColumn(
                name: "UPDATED_BY_ID",
                table: "ROLES");
        }
    }
}
