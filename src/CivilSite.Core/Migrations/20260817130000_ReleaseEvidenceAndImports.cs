using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using NetTopologySuite.Geometries;

#nullable disable

namespace CivilSite.Core.Migrations;

[DbContext(typeof(CivilSiteDbContext))]
[Migration("20260817130000_ReleaseEvidenceAndImports")]
public partial class ReleaseEvidenceAndImports : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ImportedSpatialFeatures",
            columns: table => new
            {
                Id = table.Column<string>(type: "text", nullable: false),
                SourceKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                DatasetVersion = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                SourceRecordId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                GeometryJson = table.Column<string>(type: "jsonb", nullable: false),
                Latitude = table.Column<double>(type: "double precision", nullable: true),
                Longitude = table.Column<double>(type: "double precision", nullable: true),
                SpatialGeometry = table.Column<Geometry>(type: "geography(Geometry,4326)", nullable: true),
                ApprovedFieldsJson = table.Column<string>(type: "jsonb", nullable: false),
                SchemaChecksum = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ImportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                IsActive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_ImportedSpatialFeatures", x => x.Id));

        migrationBuilder.CreateTable(
            name: "SourceContractChecks",
            columns: table => new
            {
                SourceKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Endpoint = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                DatasetVersion = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                SchemaChecksum = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                Message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_SourceContractChecks", x => x.SourceKey));

        migrationBuilder.CreateIndex(name: "IX_ImportedSpatialFeatures_Latitude_Longitude", table: "ImportedSpatialFeatures", columns: new[] { "Latitude", "Longitude" });
        migrationBuilder.CreateIndex(name: "IX_ImportedSpatialFeatures_SourceKey_IsActive_DatasetVersion", table: "ImportedSpatialFeatures", columns: new[] { "SourceKey", "IsActive", "DatasetVersion" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ImportedSpatialFeatures");
        migrationBuilder.DropTable(name: "SourceContractChecks");
    }
}
