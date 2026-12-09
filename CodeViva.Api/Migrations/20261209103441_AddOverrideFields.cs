using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CodeViva.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOverrideFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OriginalResult",
                table: "Submissions",
                type: "TEXT",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OverriddenAt",
                table: "Submissions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OverrideReason",
                table: "Submissions",
                type: "TEXT",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OriginalResult",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "OverriddenAt",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "OverrideReason",
                table: "Submissions");
        }
    }
}
