using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TecnoEdu.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationDecisionNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DecidedAt",
                table: "Reservations",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DecisionStatus",
                table: "Reservations",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DecidedAt",
                table: "Reservations");

            migrationBuilder.DropColumn(
                name: "DecisionStatus",
                table: "Reservations");
        }
    }
}
