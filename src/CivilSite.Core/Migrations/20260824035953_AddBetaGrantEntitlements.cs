using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CivilSite.Core.Migrations
{
    /// <inheritdoc />
    public partial class AddBetaGrantEntitlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AccessEndsAt",
                table: "Entitlements",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EntitlementSource",
                table: "Entitlements",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AccessEndsAt",
                table: "Entitlements");

            migrationBuilder.DropColumn(
                name: "EntitlementSource",
                table: "Entitlements");
        }
    }
}
