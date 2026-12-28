using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HyperCore.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOwnerIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Jobs_OwnerId_CreatedAt",
                table: "Jobs",
                columns: new[] { "OwnerId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Jobs_OwnerId_CreatedAt",
                table: "Jobs");
        }
    }
}
