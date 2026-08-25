using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CivilSite.Core.Migrations;

[DbContext(typeof(CivilSiteDbContext))]
[Migration("20260825090000_AddBetaDeveloperEntitlements")]
public partial class AddBetaDeveloperEntitlements : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ExternalIdentityObjectId",
            table: "Entitlements",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Entitlements_ExternalIdentityObjectId",
            table: "Entitlements",
            column: "ExternalIdentityObjectId",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Entitlements_ExternalIdentityObjectId",
            table: "Entitlements");

        migrationBuilder.DropColumn(
            name: "ExternalIdentityObjectId",
            table: "Entitlements");
    }
}
