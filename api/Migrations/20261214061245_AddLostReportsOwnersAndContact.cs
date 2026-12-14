using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PawMap.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddLostReportsOwnersAndContact : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ContactEmail",
                table: "FoundPets",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                table: "FoundPets",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "FoundPets",
                type: "text",
                nullable: false,
                defaultValue: "Found");

            // Status now holds Open or Reunited; every earlier report was an open found report (specs 0012, 0013).
            migrationBuilder.Sql("UPDATE \"FoundPets\" SET \"Status\" = 'Open' WHERE \"Status\" = 'Found';");

            migrationBuilder.AddColumn<string>(
                name: "OwnerDeviceHash",
                table: "FoundPets",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PetName",
                table: "FoundPets",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FoundPets_Kind",
                table: "FoundPets",
                column: "Kind");

            migrationBuilder.CreateIndex(
                name: "IX_FoundPets_OwnerDeviceHash",
                table: "FoundPets",
                column: "OwnerDeviceHash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE \"FoundPets\" SET \"Status\" = 'Found' WHERE \"Status\" = 'Open';");

            migrationBuilder.DropIndex(
                name: "IX_FoundPets_Kind",
                table: "FoundPets");

            migrationBuilder.DropIndex(
                name: "IX_FoundPets_OwnerDeviceHash",
                table: "FoundPets");

            migrationBuilder.DropColumn(
                name: "ContactEmail",
                table: "FoundPets");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                table: "FoundPets");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "FoundPets");

            migrationBuilder.DropColumn(
                name: "OwnerDeviceHash",
                table: "FoundPets");

            migrationBuilder.DropColumn(
                name: "PetName",
                table: "FoundPets");
        }
    }
}
