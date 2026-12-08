using CoreApi.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace coreApi.Migrations;

[DbContext(typeof(SOC2DBContext))]
[Migration("20261207150000_AddThreatObservableResults")]
public partial class AddThreatObservableResults : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AlertThreatObservables",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AlertId = table.Column<int>(type: "int", nullable: false),
                Kind = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Value = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Provider = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                ReputationScore = table.Column<int>(type: "int", nullable: true),
                SourceUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                ActorAliasesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CheckedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ApiResponse = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ErrorMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                RetryAfterUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ThreatScoreApplied = table.Column<bool>(type: "bit", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AlertThreatObservables", item => item.Id);
                table.ForeignKey(
                    name: "FK_AlertThreatObservables_Alerts_AlertId",
                    column: item => item.AlertId,
                    principalTable: "Alerts",
                    principalColumn: "AlertID",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AlertThreatObservables_AlertId_Kind_Value",
            table: "AlertThreatObservables",
            columns: new[] { "AlertId", "Kind", "Value" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable(name: "AlertThreatObservables");
}
