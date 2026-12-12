using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CompanyScorecard.Persistence.Migrations;

/// <inheritdoc />
public partial class Expenses : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "payload",
            table: "event_logs",
            type: "jsonb",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "expense_categories",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_expense_categories", x => x.id);
                table.ForeignKey(
                    name: "fk_expense_categories_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "expenses",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                expense_date = table.Column<DateOnly>(type: "date", nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                category_id = table.Column<Guid>(type: "uuid", nullable: false),
                supplier = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                job_id = table.Column<Guid>(type: "uuid", nullable: true),
                payment_status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                paid_on = table.Column<DateOnly>(type: "date", nullable: true),
                due_on = table.Column<DateOnly>(type: "date", nullable: true),
                created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_expenses", x => x.id);
                table.CheckConstraint("ck_expenses_amount_range", "amount > 0 AND amount <= 999999999.99");
                table.CheckConstraint("ck_expenses_payment_dates", "(payment_status = 'PAID' AND paid_on IS NOT NULL AND due_on IS NULL) OR (payment_status = 'TO_PAY' AND due_on IS NOT NULL AND paid_on IS NULL)");
                table.ForeignKey(
                    name: "fk_expenses_expense_categories_category_id",
                    column: x => x.category_id,
                    principalTable: "expense_categories",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_expenses_jobs_job_id",
                    column: x => x.job_id,
                    principalTable: "jobs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_expenses_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_expenses_users_created_by_user_id",
                    column: x => x.created_by_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_expense_categories_organization_id",
            table: "expense_categories",
            column: "organization_id");

        migrationBuilder.CreateIndex(
            name: "ix_expenses_category_id",
            table: "expenses",
            column: "category_id");

        migrationBuilder.CreateIndex(
            name: "ix_expenses_created_by_user_id",
            table: "expenses",
            column: "created_by_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_expenses_job_id",
            table: "expenses",
            column: "job_id");

        migrationBuilder.CreateIndex(
            name: "ix_expenses_organization_id_category_id",
            table: "expenses",
            columns: new[] { "organization_id", "category_id" });

        migrationBuilder.CreateIndex(
            name: "ix_expenses_organization_id_expense_date_created_at",
            table: "expenses",
            columns: new[] { "organization_id", "expense_date", "created_at" },
            descending: new[] { false, true, true });

        migrationBuilder.CreateIndex(
            name: "ix_expenses_organization_id_job_id",
            table: "expenses",
            columns: new[] { "organization_id", "job_id" });

        // Turkish case-insensitive unique category name per organization (AC-11); EF cannot model an expression index.
        migrationBuilder.Sql(
            "CREATE UNIQUE INDEX ux_expense_categories_organization_id_name_tr ON expense_categories (organization_id, lower(name COLLATE turkish_icu));");

        // The six default categories (spec 0010 requirement 7), idempotent: a name that exists in any letter case is
        // skipped by the unique index above (ON CONFLICT DO NOTHING), so a rerun adds nothing.
        migrationBuilder.Sql(@"
CREATE FUNCTION seed_default_expense_categories(org uuid) RETURNS void
LANGUAGE plpgsql AS $$
DECLARE
    default_name text;
BEGIN
    FOREACH default_name IN ARRAY ARRAY['Personel', 'Malzeme', 'Taşeron', 'Kira', 'Ulaşım', 'Genel gider'] LOOP
        INSERT INTO expense_categories (id, organization_id, name, created_at)
        VALUES (gen_random_uuid(), org, default_name, now())
        ON CONFLICT DO NOTHING;
    END LOOP;
END;
$$;");

        // Every creation path of an organization (seeder, tests, a later sign-up) gets the defaults, none can forget it.
        migrationBuilder.Sql(@"
CREATE FUNCTION trg_organizations_seed_expense_categories() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    PERFORM seed_default_expense_categories(NEW.id);
    RETURN NEW;
END;
$$;");
        migrationBuilder.Sql(
            "CREATE TRIGGER trg_organizations_seed_expense_categories AFTER INSERT ON organizations FOR EACH ROW EXECUTE FUNCTION trg_organizations_seed_expense_categories();");

        // Existing organizations get them when this migration ships.
        migrationBuilder.Sql("SELECT seed_default_expense_categories(id) FROM organizations;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_organizations_seed_expense_categories ON organizations;");
        migrationBuilder.Sql("DROP FUNCTION IF EXISTS trg_organizations_seed_expense_categories();");
        migrationBuilder.Sql("DROP FUNCTION IF EXISTS seed_default_expense_categories(uuid);");

        migrationBuilder.DropTable(
            name: "expenses");

        migrationBuilder.DropTable(
            name: "expense_categories");

        migrationBuilder.DropColumn(
            name: "payload",
            table: "event_logs");
    }
}
