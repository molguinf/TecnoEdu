using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TecnoEdu.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddInstituteVerificationAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VerificationReason",
                table: "Institutes",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAt",
                table: "Institutes",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedByUserId",
                table: "Institutes",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VerificationReason",
                table: "Institutes");

            migrationBuilder.DropColumn(
                name: "VerifiedAt",
                table: "Institutes");

            migrationBuilder.DropColumn(
                name: "VerifiedByUserId",
                table: "Institutes");
        }
    }
}
