using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScoreCard.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Collections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "collected_on",
                table: "revenue_lines",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "collection_note",
                table: "revenue_lines",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "collected_on",
                table: "revenue_lines");

            migrationBuilder.DropColumn(
                name: "collection_note",
                table: "revenue_lines");
        }
    }
}
