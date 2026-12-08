using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PawMap.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddModerationAndListIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Hidden",
                table: "FoundPets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PhotoPublicId",
                table: "FoundPets",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                table: "FoundPets",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ReportFlags",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FoundPetId = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    DeviceId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportFlags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportFlags_FoundPets_FoundPetId",
                        column: x => x.FoundPetId,
                        principalTable: "FoundPets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FoundPets_CreatedAt",
                table: "FoundPets",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FoundPets_Latitude_Longitude",
                table: "FoundPets",
                columns: new[] { "Latitude", "Longitude" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportFlags_FoundPetId_DeviceId",
                table: "ReportFlags",
                columns: new[] { "FoundPetId", "DeviceId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReportFlags");

            migrationBuilder.DropIndex(
                name: "IX_FoundPets_CreatedAt",
                table: "FoundPets");

            migrationBuilder.DropIndex(
                name: "IX_FoundPets_Latitude_Longitude",
                table: "FoundPets");

            migrationBuilder.DropColumn(
                name: "Hidden",
                table: "FoundPets");

            migrationBuilder.DropColumn(
                name: "PhotoPublicId",
                table: "FoundPets");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "FoundPets");
        }
    }
}
