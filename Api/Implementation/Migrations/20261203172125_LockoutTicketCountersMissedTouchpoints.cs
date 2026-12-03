using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Implementation.Migrations
{
    /// <inheritdoc />
    public partial class LockoutTicketCountersMissedTouchpoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "LockoutEnabled",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: true); // existing accounts are covered by the failed sign-in lockout too

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LockoutEnd",
                table: "Users",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RescheduleCount",
                table: "ScheduleItems",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "RescheduledFromItemId",
                table: "ScheduleItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TicketNumberCounters",
                columns: table => new
                {
                    Period = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LastValue = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketNumberCounters", x => x.Period);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleItems_RescheduledFromItemId",
                table: "ScheduleItems",
                column: "RescheduledFromItemId");

            // The model has treated (Year, WeekNumber) as non-unique for a while, since a cycle can start
            // on any day, but the database still had the original unique index. Two cycles in the same
            // ISO week then failed with a 500. Bring the database in line with the model.
            migrationBuilder.DropIndex(
                name: "IX_WeeklySchedules_Year_WeekNumber",
                table: "WeeklySchedules");

            migrationBuilder.CreateIndex(
                name: "IX_WeeklySchedules_Year_WeekNumber",
                table: "WeeklySchedules",
                columns: new[] { "Year", "WeekNumber" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TicketNumberCounters");

            migrationBuilder.DropIndex(
                name: "IX_WeeklySchedules_Year_WeekNumber",
                table: "WeeklySchedules");

            migrationBuilder.CreateIndex(
                name: "IX_WeeklySchedules_Year_WeekNumber",
                table: "WeeklySchedules",
                columns: new[] { "Year", "WeekNumber" },
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_ScheduleItems_RescheduledFromItemId",
                table: "ScheduleItems");

            migrationBuilder.DropColumn(
                name: "LockoutEnabled",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LockoutEnd",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "RescheduleCount",
                table: "ScheduleItems");

            migrationBuilder.DropColumn(
                name: "RescheduledFromItemId",
                table: "ScheduleItems");
        }
    }
}
