using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ScoreCard.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RevenuePlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "revenue_plan_first_period",
                table: "jobs",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "revenue_plan_installments",
                table: "jobs",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "revenue_plan_revision",
                table: "jobs",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "revenue_plan_template",
                table: "jobs",
                type: "character varying(24)",
                maxLength: 24,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "revenue_plan_updated_at",
                table: "jobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "revenue_plan_updated_by",
                table: "jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "revenue_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_id = table.Column<Guid>(type: "uuid", nullable: false),
                    period = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_revenue_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_revenue_lines_jobs_job_id",
                        column: x => x.job_id,
                        principalTable: "jobs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_revenue_lines_organizations_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "organizations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_jobs_revenue_plan_updated_by",
                table: "jobs",
                column: "revenue_plan_updated_by");

            migrationBuilder.CreateIndex(
                name: "ix_revenue_lines_job_id",
                table: "revenue_lines",
                column: "job_id");

            migrationBuilder.CreateIndex(
                name: "ix_revenue_lines_tenant_id_job_id",
                table: "revenue_lines",
                columns: new[] { "tenant_id", "job_id" });

            migrationBuilder.AddForeignKey(
                name: "fk_jobs_users_revenue_plan_updated_by",
                table: "jobs",
                column: "revenue_plan_updated_by",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_jobs_users_revenue_plan_updated_by",
                table: "jobs");

            migrationBuilder.DropTable(
                name: "revenue_lines");

            migrationBuilder.DropIndex(
                name: "ix_jobs_revenue_plan_updated_by",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "revenue_plan_first_period",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "revenue_plan_installments",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "revenue_plan_revision",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "revenue_plan_template",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "revenue_plan_updated_at",
                table: "jobs");

            migrationBuilder.DropColumn(
                name: "revenue_plan_updated_by",
                table: "jobs");
        }
    }
}
