using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace coreApi.Migrations
{
    /// <inheritdoc />
    public partial class AddDemoCustomerTicketWritePermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DemoCustomerTicketWriteGrants",
                columns: table => new
                {
                    RolID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RechtID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RechtCreated = table.Column<bool>(type: "bit", nullable: false),
                },
                constraints: table => table.PrimaryKey("PK_DemoCustomerTicketWriteGrants", x => x.RolID));

            migrationBuilder.Sql("""
                DECLARE @RechtID uniqueidentifier;
                DECLARE @RechtCreated bit = 0;
                DECLARE @HasDemoUsers bit = CASE WHEN EXISTS (
                    SELECT 1
                    FROM [Gebruikers] AS gebruiker
                    INNER JOIN [Klanten] AS klant ON klant.[KlantID] = gebruiker.[KlantID]
                    WHERE LOWER(LTRIM(RTRIM(klant.[naam]))) = N'demo'
                ) THEN 1 ELSE 0 END;

                SELECT @RechtID = [RechtID]
                FROM [Rechten]
                WHERE [Naam] = N'tickets.schrijven';

                IF @RechtID IS NULL AND @HasDemoUsers = 1
                BEGIN
                    SET @RechtID = NEWID();
                    SET @RechtCreated = 1;
                    INSERT INTO [Rechten] ([RechtID], [Naam], [Beschrijving])
                    VALUES (@RechtID, N'tickets.schrijven', N'Maak tickets aan voor de eigen klant.');
                END;

                IF @RechtID IS NOT NULL
                BEGIN
                    INSERT INTO [DemoCustomerTicketWriteGrants] ([RolID], [RechtID], [RechtCreated])
                    SELECT DISTINCT gebruiker.[RolID], @RechtID, @RechtCreated
                    FROM [Gebruikers] AS gebruiker
                    INNER JOIN [Klanten] AS klant ON klant.[KlantID] = gebruiker.[KlantID]
                    WHERE LOWER(LTRIM(RTRIM(klant.[naam]))) = N'demo'
                      AND NOT EXISTS (
                          SELECT 1
                          FROM [RechtRol] AS koppeling
                          WHERE koppeling.[RechtenRechtID] = @RechtID
                            AND koppeling.[RollenRolID] = gebruiker.[RolID]
                      );

                    INSERT INTO [RechtRol] ([RechtenRechtID], [RollenRolID])
                    SELECT grantInfo.[RechtID], grantInfo.[RolID]
                    FROM [DemoCustomerTicketWriteGrants] AS grantInfo
                    WHERE NOT EXISTS (
                        SELECT 1
                        FROM [RechtRol] AS koppeling
                        WHERE koppeling.[RechtenRechtID] = grantInfo.[RechtID]
                          AND koppeling.[RollenRolID] = grantInfo.[RolID]
                    );
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE koppeling
                FROM [RechtRol] AS koppeling
                INNER JOIN [DemoCustomerTicketWriteGrants] AS grantInfo
                    ON grantInfo.[RechtID] = koppeling.[RechtenRechtID]
                   AND grantInfo.[RolID] = koppeling.[RollenRolID];

                DELETE recht
                FROM [Rechten] AS recht
                WHERE EXISTS (
                        SELECT 1
                        FROM [DemoCustomerTicketWriteGrants] AS grantInfo
                        WHERE grantInfo.[RechtID] = recht.[RechtID]
                          AND grantInfo.[RechtCreated] = 1
                    )
                  AND NOT EXISTS (
                        SELECT 1
                        FROM [RechtRol] AS koppeling
                        WHERE koppeling.[RechtenRechtID] = recht.[RechtID]
                    );
                """);

            migrationBuilder.DropTable(name: "DemoCustomerTicketWriteGrants");
        }
    }
}
