using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VetKlinikRHTS.Migrations
{
    /// <inheritdoc />
    public partial class AddExaminationNote : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExaminationNote",
                table: "Appointments",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExaminationNote",
                table: "Appointments");
        }
    }
}
