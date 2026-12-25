using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PawMap.Api.Migrations
{
    /// <inheritdoc />
    public partial class AuditRemediation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Flags used to store the raw device id, which also works as the key to that device's reports.
            // Replace each one with the hash the API now compares against (spec 0015).
            migrationBuilder.Sql("UPDATE \"ReportFlags\" SET \"DeviceId\" = encode(sha256(convert_to(btrim(\"DeviceId\"), 'UTF8')), 'hex');");

            migrationBuilder.AddColumn<string>(
                name: "NetworkHash",
                table: "ReportFlags",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubmissionKey",
                table: "FoundPets",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReportFlags_Reason",
                table: "ReportFlags",
                sql: "\"Reason\" IN ('Spam', 'Inappropriate', 'WrongLocation', 'Other')");

            migrationBuilder.CreateIndex(
                name: "IX_FoundPets_OwnerDeviceHash_SubmissionKey",
                table: "FoundPets",
                columns: new[] { "OwnerDeviceHash", "SubmissionKey" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_FoundPets_Kind",
                table: "FoundPets",
                sql: "\"Kind\" IN ('Found', 'Lost')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FoundPets_Species",
                table: "FoundPets",
                sql: "\"Species\" IN ('Dog', 'Cat', 'Other')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_FoundPets_Status",
                table: "FoundPets",
                sql: "\"Status\" IN ('Open', 'Reunited')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The device id hashes stay: they can't be turned back into ids, and an older API still accepts them.
            migrationBuilder.DropCheckConstraint(
                name: "CK_ReportFlags_Reason",
                table: "ReportFlags");

            migrationBuilder.DropIndex(
                name: "IX_FoundPets_OwnerDeviceHash_SubmissionKey",
                table: "FoundPets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FoundPets_Kind",
                table: "FoundPets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FoundPets_Species",
                table: "FoundPets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_FoundPets_Status",
                table: "FoundPets");

            migrationBuilder.DropColumn(
                name: "NetworkHash",
                table: "ReportFlags");

            migrationBuilder.DropColumn(
                name: "SubmissionKey",
                table: "FoundPets");
        }
    }
}
