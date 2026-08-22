using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CivilSite.Core.Migrations
{
    /// <inheritdoc />
    public partial class EnablePostgisAndHardenBilling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:postgis", ",,");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EventCreatedAt",
                table: "WebhookEvents",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "Outcome",
                table: "WebhookEvents",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "processed");

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "WebhookEvents",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "legacy");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "GraceEndsAt",
                table: "Entitlements",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastStripeEventCreatedAt",
                table: "Entitlements",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StripeStatus",
                table: "Entitlements",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EventCreatedAt",
                table: "WebhookEvents");

            migrationBuilder.DropColumn(
                name: "Outcome",
                table: "WebhookEvents");

            migrationBuilder.DropColumn(
                name: "Type",
                table: "WebhookEvents");

            migrationBuilder.DropColumn(
                name: "GraceEndsAt",
                table: "Entitlements");

            migrationBuilder.DropColumn(
                name: "LastStripeEventCreatedAt",
                table: "Entitlements");

            migrationBuilder.DropColumn(
                name: "StripeStatus",
                table: "Entitlements");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:postgis", ",,");
        }
    }
}
