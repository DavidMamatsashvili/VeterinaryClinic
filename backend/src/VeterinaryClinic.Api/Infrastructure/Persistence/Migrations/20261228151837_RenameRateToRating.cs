using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VeterinaryClinic.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RenameRateToRating : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Employees_Rate",
                table: "Employees");

            migrationBuilder.AddColumn<decimal>(
                name: "Rating",
                table: "Employees",
                type: "decimal(2,1)",
                precision: 2,
                scale: 1,
                nullable: true);

            // Old rates that are valid ratings are kept; others had another meaning and are dropped.
            migrationBuilder.Sql(
                "UPDATE [Employees] SET [Rating] = ROUND([Rate], 1) WHERE [Rate] BETWEEN 1 AND 5");

            migrationBuilder.DropColumn(
                name: "Rate",
                table: "Employees");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Employees_Rating",
                table: "Employees",
                sql: "[Rating] BETWEEN 1 AND 5");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Employees_Rating",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "Rating",
                table: "Employees");

            migrationBuilder.AddColumn<decimal>(
                name: "Rate",
                table: "Employees",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Employees_Rate",
                table: "Employees",
                sql: "[Rate] >= 0");
        }
    }
}
