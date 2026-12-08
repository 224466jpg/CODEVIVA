using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CodeViva.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddVivaFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ErrorMessage",
                table: "Submissions",
                type: "TEXT",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuestionsJson",
                table: "Submissions",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "RisksJson",
                table: "Submissions",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ErrorMessage",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "QuestionsJson",
                table: "Submissions");

            migrationBuilder.DropColumn(
                name: "RisksJson",
                table: "Submissions");
        }
    }
}
