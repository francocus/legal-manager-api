using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LegalManager.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCantoriDemoFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "VisibleToClient",
                table: "Documents",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ChecklistJson",
                table: "Cases",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Cuij",
                table: "Cases",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsExtrajudicial",
                table: "Cases",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MedicalExpert",
                table: "Cases",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "NextHearingDate",
                table: "Cases",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NextHearingLocation",
                table: "Cases",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NextHearingNotes",
                table: "Cases",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NextHearingTime",
                table: "Cases",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TimelineJson",
                table: "Cases",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VisibleToClient",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "ChecklistJson",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "Cuij",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "IsExtrajudicial",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "MedicalExpert",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "NextHearingDate",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "NextHearingLocation",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "NextHearingNotes",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "NextHearingTime",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "TimelineJson",
                table: "Cases");
        }
    }
}
