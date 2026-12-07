using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace coreApi.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizationSla : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "FirstResponseTime",
                table: "Alerts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResolutionSlaDeadline",
                table: "Alerts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ResponseSlaDeadline",
                table: "Alerts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SlaPolicies",
                columns: table => new
                {
                    KlantID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    WorkingDaysMask = table.Column<int>(type: "int", nullable: false),
                    BusinessDayStart = table.Column<TimeOnly>(type: "time", nullable: false),
                    BusinessDayEnd = table.Column<TimeOnly>(type: "time", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SlaPolicies", x => x.KlantID);
                    table.ForeignKey(
                        name: "FK_SlaPolicies_Klanten_KlantID",
                        column: x => x.KlantID,
                        principalTable: "Klanten",
                        principalColumn: "KlantID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SlaPriorityRules",
                columns: table => new
                {
                    KlantID = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    ResponseTarget = table.Column<int>(type: "int", nullable: false),
                    ResponseTargetUnit = table.Column<int>(type: "int", nullable: false),
                    ResolutionTarget = table.Column<int>(type: "int", nullable: false),
                    ResolutionTargetUnit = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SlaPriorityRules", x => new { x.KlantID, x.Priority });
                    table.ForeignKey(
                        name: "FK_SlaPriorityRules_SlaPolicies_KlantID",
                        column: x => x.KlantID,
                        principalTable: "SlaPolicies",
                        principalColumn: "KlantID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql(@"
INSERT INTO [SlaPolicies]
    ([KlantID], [TimeZoneId], [WorkingDaysMask], [BusinessDayStart], [BusinessDayEnd])
SELECT [KlantID], N'UTC', 31, '09:00:00', '17:00:00'
FROM [Klanten];

INSERT INTO [SlaPriorityRules]
    ([KlantID], [Priority], [ResponseTarget], [ResponseTargetUnit], [ResolutionTarget], [ResolutionTargetUnit])
SELECT klant.[KlantID], slaRule.[Priority], slaRule.[ResponseTarget], slaRule.[ResponseTargetUnit],
       slaRule.[ResolutionTarget], slaRule.[ResolutionTargetUnit]
FROM [Klanten] AS klant
CROSS JOIN (VALUES
    (1, 15, 1, 4, 2),
    (2, 60, 1, 8, 2),
    (3, 4, 2, 24, 2),
    (4, 1, 3, 5, 3)
) AS slaRule ([Priority], [ResponseTarget], [ResponseTargetUnit], [ResolutionTarget], [ResolutionTargetUnit]);

;WITH TargetRows AS
(
    SELECT [AlertID], [DetectionTime], CAST('R' AS char(1)) AS [TargetKind],
           CASE [Severity]
               WHEN N'Critical' THEN 15
               WHEN N'High' THEN 60
               WHEN N'Medium' THEN 240
               WHEN N'Low' THEN 480
           END AS [TargetMinutes]
    FROM [Alerts]
    WHERE [Severity] IN (N'Critical', N'High', N'Medium', N'Low')
    UNION ALL
    SELECT [AlertID], [DetectionTime], CAST('S' AS char(1)),
           CASE [Severity]
               WHEN N'Critical' THEN 240
               WHEN N'High' THEN 480
               WHEN N'Medium' THEN 1440
               WHEN N'Low' THEN 2400
           END
    FROM [Alerts]
    WHERE [Severity] IN (N'Critical', N'High', N'Medium', N'Low')
),
Calendar AS
(
    SELECT [AlertID], [DetectionTime], [TargetKind], [TargetMinutes],
           0 AS [DayOffset], CAST([DetectionTime] AS date) AS [WorkDate]
    FROM TargetRows
    UNION ALL
    SELECT [AlertID], [DetectionTime], [TargetKind], [TargetMinutes],
           [DayOffset] + 1, DATEADD(day, 1, [WorkDate])
    FROM Calendar
    WHERE [DayOffset] < 14
),
Windows AS
(
    SELECT *,
           DATEADD(hour, 9, CAST([WorkDate] AS datetime2)) AS [OpensAt],
           DATEADD(hour, 17, CAST([WorkDate] AS datetime2)) AS [ClosesAt]
    FROM Calendar
),
Available AS
(
    SELECT *,
           CASE WHEN DATEDIFF(day, '19000101', [WorkDate]) % 7 < 5
                THEN CASE WHEN
                    CASE WHEN [DayOffset] = 0 AND [DetectionTime] > [OpensAt]
                         THEN [DetectionTime] ELSE [OpensAt] END < [ClosesAt]
                    THEN DATEDIFF(minute,
                        CASE WHEN [DayOffset] = 0 AND [DetectionTime] > [OpensAt]
                             THEN [DetectionTime] ELSE [OpensAt] END,
                        [ClosesAt])
                    ELSE 0 END
                ELSE 0 END AS [AvailableMinutes],
           CASE WHEN [DayOffset] = 0 AND [DetectionTime] > [OpensAt]
                THEN [DetectionTime] ELSE [OpensAt] END AS [WindowStart]
    FROM Windows
),
Totals AS
(
    SELECT *,
           COALESCE(SUM([AvailableMinutes]) OVER (
               PARTITION BY [AlertID], [TargetKind]
               ORDER BY [DayOffset]
               ROWS BETWEEN UNBOUNDED PRECEDING AND 1 PRECEDING), 0) AS [PreviousMinutes]
    FROM Available
),
DueDates AS
(
    SELECT [AlertID], [TargetKind],
           DATEADD(minute, [TargetMinutes] - [PreviousMinutes], [WindowStart]) AS [Deadline]
    FROM Totals
    WHERE [TargetMinutes] > [PreviousMinutes]
      AND [TargetMinutes] <= [PreviousMinutes] + [AvailableMinutes]
)
UPDATE alert
SET [ResponseSlaDeadline] = response.[Deadline],
    [ResolutionSlaDeadline] = resolution.[Deadline]
FROM [Alerts] AS alert
LEFT JOIN DueDates AS response
    ON response.[AlertID] = alert.[AlertID] AND response.[TargetKind] = 'R'
LEFT JOIN DueDates AS resolution
    ON resolution.[AlertID] = alert.[AlertID] AND resolution.[TargetKind] = 'S'
OPTION (MAXRECURSION 1000);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SlaPriorityRules");

            migrationBuilder.DropTable(
                name: "SlaPolicies");

            migrationBuilder.DropColumn(
                name: "FirstResponseTime",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "ResolutionSlaDeadline",
                table: "Alerts");

            migrationBuilder.DropColumn(
                name: "ResponseSlaDeadline",
                table: "Alerts");
        }
    }
}
