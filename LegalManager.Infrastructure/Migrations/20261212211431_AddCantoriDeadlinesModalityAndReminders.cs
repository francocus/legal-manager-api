using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LegalManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCantoriDeadlinesModalityAndReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "CriticalDeadlineDate",
                table: "Cases",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CriticalDeadlineLabel",
                table: "Cases",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeadlineReminderSentAt",
                table: "Cases",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "HearingReminderSentAt",
                table: "Cases",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsVirtual",
                table: "Appointments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MeetingUrl",
                table: "Appointments",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReminderEmailSentAt",
                table: "Appointments",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CriticalDeadlineDate",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "CriticalDeadlineLabel",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "DeadlineReminderSentAt",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "HearingReminderSentAt",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "IsVirtual",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "MeetingUrl",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "ReminderEmailSentAt",
                table: "Appointments");
        }
    }
}
