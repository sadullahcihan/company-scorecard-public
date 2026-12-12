using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CompanyScorecard.Persistence.Migrations;

/// <inheritdoc />
public partial class Targets : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "target_years",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                metric = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_target_years", x => x.id);
                table.CheckConstraint("ck_target_years_year_range", "year BETWEEN 2000 AND 2100");
                table.ForeignKey(
                    name: "fk_target_years_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "targets",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                target_year_id = table.Column<Guid>(type: "uuid", nullable: false),
                month = table.Column<DateOnly>(type: "date", nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_targets", x => x.id);
                table.CheckConstraint("ck_targets_amount_range", "amount >= 0 AND amount <= 999999999 AND amount = trunc(amount)");
                table.CheckConstraint("ck_targets_month_first_day", "extract(day from month) = 1");
                table.ForeignKey(
                    name: "fk_targets_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_targets_target_years_target_year_id",
                    column: x => x.target_year_id,
                    principalTable: "target_years",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_target_years_organization_id_metric_year",
            table: "target_years",
            columns: new[] { "organization_id", "metric", "year" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_targets_organization_id",
            table: "targets",
            column: "organization_id");

        migrationBuilder.CreateIndex(
            name: "ix_targets_target_year_id_month",
            table: "targets",
            columns: new[] { "target_year_id", "month" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "targets");

        migrationBuilder.DropTable(
            name: "target_years");
    }
}
