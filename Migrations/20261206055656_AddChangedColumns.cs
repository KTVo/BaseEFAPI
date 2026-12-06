using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BaseEFAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddChangedColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ChangedColumns",
                table: "AgencyAdministrator",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ChangedColumns",
                table: "AgencyAdministrator");
        }
    }
}
