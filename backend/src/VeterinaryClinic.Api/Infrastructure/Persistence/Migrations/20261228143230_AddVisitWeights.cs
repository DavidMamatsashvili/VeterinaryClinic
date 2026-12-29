using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VeterinaryClinic.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVisitWeights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AppointmentId",
                table: "PetWeights",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PetWeights_AppointmentId",
                table: "PetWeights",
                column: "AppointmentId");

            migrationBuilder.AddForeignKey(
                name: "FK_PetWeights_Appointments_AppointmentId",
                table: "PetWeights",
                column: "AppointmentId",
                principalTable: "Appointments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PetWeights_Appointments_AppointmentId",
                table: "PetWeights");

            migrationBuilder.DropIndex(
                name: "IX_PetWeights_AppointmentId",
                table: "PetWeights");

            migrationBuilder.DropColumn(
                name: "AppointmentId",
                table: "PetWeights");
        }
    }
}
