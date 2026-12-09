using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Module.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUploads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PHOTO",
                table: "USERS");

            migrationBuilder.AddColumn<long>(
                name: "PHOTO_ID",
                table: "USERS",
                type: "NUMBER(19)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "UPLOADS",
                columns: table => new
                {
                    ID = table.Column<long>(type: "NUMBER(19)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    PUBLIC_ID = table.Column<string>(type: "NVARCHAR2(255)", maxLength: 255, nullable: false),
                    URL = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: false),
                    SECURE_URL = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: false),
                    RESOURCE_TYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    FORMAT = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    ORIGINAL_FILENAME = table.Column<string>(type: "NVARCHAR2(255)", maxLength: 255, nullable: true),
                    WIDTH = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    HEIGHT = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    BYTES = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    PHASH = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: true),
                    PLACEHOLDER = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    BLURHASH = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: true),
                    TAGS = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    EAGER = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    COLORS = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    FACES = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    PREDOMINANT = table.Column<string>(type: "NVARCHAR2(2000)", nullable: true),
                    UPLOADED_BY_ID = table.Column<long>(type: "NUMBER(19)", nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    UPDATED_AT = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UPLOADS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_UPLOADS_USERS_UPLOADED_BY_ID",
                        column: x => x.UPLOADED_BY_ID,
                        principalTable: "USERS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_USERS_PHOTO_ID",
                table: "USERS",
                column: "PHOTO_ID");

            migrationBuilder.CreateIndex(
                name: "IX_UPLOADS_CREATED_AT",
                table: "UPLOADS",
                column: "CREATED_AT");

            migrationBuilder.CreateIndex(
                name: "IX_UPLOADS_PUBLIC_ID",
                table: "UPLOADS",
                column: "PUBLIC_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UPLOADS_UPLOADED_BY_ID",
                table: "UPLOADS",
                column: "UPLOADED_BY_ID");

            migrationBuilder.AddForeignKey(
                name: "FK_USERS_UPLOADS_PHOTO_ID",
                table: "USERS",
                column: "PHOTO_ID",
                principalTable: "UPLOADS",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_USERS_UPLOADS_PHOTO_ID",
                table: "USERS");

            migrationBuilder.DropTable(
                name: "UPLOADS");

            migrationBuilder.DropIndex(
                name: "IX_USERS_PHOTO_ID",
                table: "USERS");

            migrationBuilder.DropColumn(
                name: "PHOTO_ID",
                table: "USERS");

            migrationBuilder.AddColumn<string>(
                name: "PHOTO",
                table: "USERS",
                type: "NVARCHAR2(500)",
                maxLength: 500,
                nullable: true);
        }
    }
}
