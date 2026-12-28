using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HyperCore.Api.Migrations
{
    /// <inheritdoc />
    public partial class SwitchToImageJobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Limit",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "Result",
                table: "Jobs");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "Limit",
                table: "Jobs",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "Result",
                table: "Jobs",
                type: "bigint",
                nullable: true);
        }
    }
}
