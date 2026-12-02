using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TecnoEdu.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationRequestLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reservations_OfferingId_UserId",
                table: "Reservations");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_OfferingId_UserId",
                table: "Reservations",
                columns: new[] { "OfferingId", "UserId" },
                unique: true,
                filter: "[Status] <> N'Cancelled' AND [Status] <> N'Rejected'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reservations_OfferingId_UserId",
                table: "Reservations");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_OfferingId_UserId",
                table: "Reservations",
                columns: new[] { "OfferingId", "UserId" },
                unique: true,
                filter: "[Status] = N'Confirmed'");
        }
    }
}
