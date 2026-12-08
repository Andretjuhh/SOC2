using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using CoreApi.Data;

#nullable disable

namespace coreApi.Migrations
{
    [DbContext(typeof(SOC2DBContext))]
    [Migration("20261203100000_AddAlertThreatIntelligence")]
    public partial class AddAlertThreatIntelligence : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SourceIp",
                table: "Alerts",
                type: "nvarchar(45)",
                maxLength: 45,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ThreatProviderConfidenceScore",
                table: "Alerts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ThreatProvider",
                table: "Alerts",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ThreatScore",
                table: "Alerts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "ThreatCheckedAt",
                table: "Alerts",
                type: "datetime2",
                nullable: true);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "SourceIp", table: "Alerts");
            migrationBuilder.DropColumn(name: "ThreatProviderConfidenceScore", table: "Alerts");
            migrationBuilder.DropColumn(name: "ThreatProvider", table: "Alerts");
            migrationBuilder.DropColumn(name: "ThreatScore", table: "Alerts");
            migrationBuilder.DropColumn(name: "ThreatCheckedAt", table: "Alerts");
        }
    }
}
