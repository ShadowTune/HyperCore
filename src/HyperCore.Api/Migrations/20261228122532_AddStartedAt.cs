using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HyperCore.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddStartedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StartedAt",
                table: "Jobs",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "Jobs");
        }
    }
}
