using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PawMap.Api.Migrations
{
    /// <inheritdoc />
    public partial class BlockAndHidePosters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BlockedPosters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DeviceHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlockedPosters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "HiddenPosters",
                columns: table => new
                {
                    ViewerHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PosterHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HiddenPosters", x => new { x.ViewerHash, x.PosterHash });
                });

            migrationBuilder.CreateIndex(
                name: "IX_BlockedPosters_DeviceHash",
                table: "BlockedPosters",
                column: "DeviceHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BlockedPosters");

            migrationBuilder.DropTable(
                name: "HiddenPosters");
        }
    }
}
