using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CheckLiveBot.Migrations
{
    /// <inheritdoc />
    public partial class AddStatusChangeAndNotified : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "LastNotifiedStatus",
                table: "TrackedUids",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastStatusChange",
                table: "TrackedUids",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastNotifiedStatus",
                table: "TrackedUids");

            migrationBuilder.DropColumn(
                name: "LastStatusChange",
                table: "TrackedUids");
        }
    }
}
