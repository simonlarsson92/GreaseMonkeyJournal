using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreaseMonkeyJournal.Migrations
{
    /// <inheritdoc />
    public partial class AddRecurringReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsRecurring",
                table: "Reminders",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceIntervalDays",
                table: "Reminders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RecurrenceIntervalSpeedometerUnits",
                table: "Reminders",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsRecurring",
                table: "Reminders");

            migrationBuilder.DropColumn(
                name: "RecurrenceIntervalDays",
                table: "Reminders");

            migrationBuilder.DropColumn(
                name: "RecurrenceIntervalSpeedometerUnits",
                table: "Reminders");
        }
    }
}
