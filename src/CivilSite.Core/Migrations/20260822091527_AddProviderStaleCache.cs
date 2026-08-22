using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CivilSite.Core.Migrations
{
    /// <inheritdoc />
    public partial class AddProviderStaleCache : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StaleUntil",
                table: "ProviderCacheEntries",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "StaleUntil",
                table: "ProviderCacheEntries");
        }
    }
}
