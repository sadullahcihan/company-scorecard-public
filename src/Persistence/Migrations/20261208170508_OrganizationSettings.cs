using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CompanyScorecard.Persistence.Migrations;

/// <inheritdoc />
public partial class OrganizationSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "fiscal_year_start_month",
            table: "organizations",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddCheckConstraint(
            name: "ck_organizations_fiscal_year_start_month",
            table: "organizations",
            sql: "fiscal_year_start_month BETWEEN 1 AND 12");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_organizations_fiscal_year_start_month",
            table: "organizations");

        migrationBuilder.DropColumn(
            name: "fiscal_year_start_month",
            table: "organizations");
    }
}
