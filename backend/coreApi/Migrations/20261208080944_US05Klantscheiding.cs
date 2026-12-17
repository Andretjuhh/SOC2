using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace coreApi.Migrations
{
    /// <inheritdoc />
    public partial class US05Klantscheiding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Beveiligingsgebeurtenissen",
                columns: table => new
                {
                    BeveiligingsgebeurtenisID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Tijdstip = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GebruikerID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Actie = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Soort = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    RecordID = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    KlantID = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Beveiligingsgebeurtenissen", x => x.BeveiligingsgebeurtenisID);
                });

            migrationBuilder.CreateTable(
                name: "GebruikerKlanten",
                columns: table => new
                {
                    GebruikerID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KlantID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToegekendOp = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GebruikerKlanten", x => new { x.GebruikerID, x.KlantID });
                    table.ForeignKey(
                        name: "FK_GebruikerKlanten_Gebruikers_GebruikerID",
                        column: x => x.GebruikerID,
                        principalTable: "Gebruikers",
                        principalColumn: "GebruikerID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GebruikerKlanten_Klanten_KlantID",
                        column: x => x.KlantID,
                        principalTable: "Klanten",
                        principalColumn: "KlantID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Beveiligingsgebeurtenissen_GebruikerID",
                table: "Beveiligingsgebeurtenissen",
                column: "GebruikerID");

            migrationBuilder.CreateIndex(
                name: "IX_Beveiligingsgebeurtenissen_Tijdstip",
                table: "Beveiligingsgebeurtenissen",
                column: "Tijdstip");

            migrationBuilder.CreateIndex(
                name: "IX_GebruikerKlanten_KlantID",
                table: "GebruikerKlanten",
                column: "KlantID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Beveiligingsgebeurtenissen");

            migrationBuilder.DropTable(
                name: "GebruikerKlanten");
        }
    }
}
