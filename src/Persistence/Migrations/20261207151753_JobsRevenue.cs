using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CompanyScorecard.Persistence.Migrations;

/// <inheritdoc />
public partial class JobsRevenue : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<Guid>(
            name: "actor_user_id",
            table: "event_logs",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");

        migrationBuilder.CreateTable(
            name: "job_number_counters",
            columns: table => new
            {
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                last_number = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_job_number_counters", x => x.organization_id);
                table.ForeignKey(
                    name: "fk_job_number_counters_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "jobs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                quote_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                responsible_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                contract_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                payment_term_days = table.Column<int>(type: "integer", nullable: false),
                last_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_jobs", x => x.id);
                table.CheckConstraint("ck_jobs_contract_amount_range", "contract_amount > 0 AND contract_amount <= 999999999.99");
                table.CheckConstraint("ck_jobs_payment_term_days_range", "payment_term_days >= 0 AND payment_term_days <= 365");
                table.ForeignKey(
                    name: "fk_jobs_customers_customer_id",
                    column: x => x.customer_id,
                    principalTable: "customers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_jobs_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_jobs_quotes_quote_id",
                    column: x => x.quote_id,
                    principalTable: "quotes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_jobs_users_responsible_user_id",
                    column: x => x.responsible_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "plan_items",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                job_id = table.Column<Guid>(type: "uuid", nullable: false),
                position = table.Column<int>(type: "integer", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                expected_date = table.Column<DateOnly>(type: "date", nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_plan_items", x => x.id);
                table.CheckConstraint("ck_plan_items_amount_range", "amount > 0 AND amount <= 999999999.99");
                table.ForeignKey(
                    name: "fk_plan_items_jobs_job_id",
                    column: x => x.job_id,
                    principalTable: "jobs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_plan_items_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "invoices",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                job_id = table.Column<Guid>(type: "uuid", nullable: false),
                plan_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                invoice_date = table.Column<DateOnly>(type: "date", nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                payment_term_days = table.Column<int>(type: "integer", nullable: false),
                due_date = table.Column<DateOnly>(type: "date", nullable: false),
                created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cancelled_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                cancel_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_invoices", x => x.id);
                table.CheckConstraint("ck_invoices_amount_range", "amount > 0 AND amount <= 999999999.99");
                table.CheckConstraint("ck_invoices_due_date", "due_date = invoice_date + payment_term_days");
                table.CheckConstraint("ck_invoices_payment_term_days_range", "payment_term_days >= 0 AND payment_term_days <= 365");
                table.ForeignKey(
                    name: "fk_invoices_jobs_job_id",
                    column: x => x.job_id,
                    principalTable: "jobs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_invoices_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_invoices_plan_items_plan_item_id",
                    column: x => x.plan_item_id,
                    principalTable: "plan_items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_invoices_users_cancelled_by_user_id",
                    column: x => x.cancelled_by_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_invoices_users_created_by_user_id",
                    column: x => x.created_by_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "collections",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                job_id = table.Column<Guid>(type: "uuid", nullable: false),
                invoice_id = table.Column<Guid>(type: "uuid", nullable: false),
                collection_date = table.Column<DateOnly>(type: "date", nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cancelled_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                cancel_reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_collections", x => x.id);
                table.CheckConstraint("ck_collections_amount_range", "amount > 0 AND amount <= 999999999.99");
                table.ForeignKey(
                    name: "fk_collections_invoices_invoice_id",
                    column: x => x.invoice_id,
                    principalTable: "invoices",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_collections_jobs_job_id",
                    column: x => x.job_id,
                    principalTable: "jobs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_collections_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_collections_users_cancelled_by_user_id",
                    column: x => x.cancelled_by_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_collections_users_created_by_user_id",
                    column: x => x.created_by_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_collections_cancelled_by_user_id",
            table: "collections",
            column: "cancelled_by_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_collections_created_by_user_id",
            table: "collections",
            column: "created_by_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_collections_invoice_id",
            table: "collections",
            column: "invoice_id");

        migrationBuilder.CreateIndex(
            name: "ix_collections_job_id",
            table: "collections",
            column: "job_id");

        migrationBuilder.CreateIndex(
            name: "ix_collections_organization_id",
            table: "collections",
            column: "organization_id");

        migrationBuilder.CreateIndex(
            name: "ix_invoices_cancelled_by_user_id",
            table: "invoices",
            column: "cancelled_by_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_invoices_created_by_user_id",
            table: "invoices",
            column: "created_by_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_invoices_job_id",
            table: "invoices",
            column: "job_id");

        migrationBuilder.CreateIndex(
            name: "ix_invoices_organization_id",
            table: "invoices",
            column: "organization_id");

        migrationBuilder.CreateIndex(
            name: "ux_invoices_plan_item_id_active",
            table: "invoices",
            column: "plan_item_id",
            unique: true,
            filter: "cancelled_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_jobs_customer_id",
            table: "jobs",
            column: "customer_id");

        migrationBuilder.CreateIndex(
            name: "ix_jobs_organization_id_last_changed_at",
            table: "jobs",
            columns: new[] { "organization_id", "last_changed_at" },
            descending: new[] { false, true });

        migrationBuilder.CreateIndex(
            name: "ix_jobs_responsible_user_id",
            table: "jobs",
            column: "responsible_user_id");

        migrationBuilder.CreateIndex(
            name: "ux_jobs_organization_id_number",
            table: "jobs",
            columns: new[] { "organization_id", "number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_jobs_quote_id",
            table: "jobs",
            column: "quote_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_plan_items_job_id",
            table: "plan_items",
            column: "job_id");

        migrationBuilder.CreateIndex(
            name: "ix_plan_items_organization_id",
            table: "plan_items",
            column: "organization_id");

        // Invoice numbers: unique per organization over every row (a cancelled number is not reused), ignoring
        // Turkish letter case; EF cannot model an expression index (same as the customer title index).
        migrationBuilder.Sql(
            "CREATE UNIQUE INDEX ux_invoices_organization_id_number_tr ON invoices (organization_id, lower(number COLLATE turkish_icu));");

        // Facts (spec 0009 requirement 12): DELETE and TRUNCATE are refused; UPDATE only sets the three cancel
        // columns once, on a row that is not cancelled yet (updated_at, which the DbContext stamps, may move too).
        migrationBuilder.Sql(
            """
            CREATE FUNCTION forbid_fact_change() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF TG_OP = 'UPDATE'
                   AND OLD.cancelled_at IS NULL
                   AND NEW.cancelled_at IS NOT NULL
                   AND (to_jsonb(NEW) - 'cancelled_at' - 'cancelled_by_user_id' - 'cancel_reason' - 'updated_at')
                     = (to_jsonb(OLD) - 'cancelled_at' - 'cancelled_by_user_id' - 'cancel_reason' - 'updated_at') THEN
                    RETURN NEW;
                END IF;

                RAISE EXCEPTION 'fact table %: % is not allowed', TG_TABLE_NAME, TG_OP;
            END;
            $$;
            """);
        foreach (var table in new[] { "invoices", "collections" })
        {
            migrationBuilder.Sql(
                $"CREATE TRIGGER trg_{table}_facts BEFORE UPDATE OR DELETE ON {table} FOR EACH ROW EXECUTE FUNCTION forbid_fact_change();");
            migrationBuilder.Sql(
                $"CREATE TRIGGER trg_{table}_no_truncate BEFORE TRUNCATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION forbid_fact_change();");
        }

        // Every WON quote gets its job, with a "Sistem" event (requirement 2).
        migrationBuilder.Sql(JobsBackfillSql.Script);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Dev-only: the job events have no actor ("Sistem" backfill), so they go before the column is NOT NULL again.
        // The append-only trigger is lifted for that one statement.
        migrationBuilder.Sql("ALTER TABLE event_logs DISABLE TRIGGER trg_event_logs_append_only;");
        migrationBuilder.Sql("DELETE FROM event_logs WHERE entity_type = 'Job';");
        migrationBuilder.Sql("ALTER TABLE event_logs ENABLE TRIGGER trg_event_logs_append_only;");

        migrationBuilder.DropTable(
            name: "collections");

        migrationBuilder.DropTable(
            name: "job_number_counters");

        migrationBuilder.DropTable(
            name: "invoices");

        migrationBuilder.DropTable(
            name: "plan_items");

        migrationBuilder.DropTable(
            name: "jobs");

        migrationBuilder.Sql("DROP FUNCTION IF EXISTS forbid_fact_change();");

        migrationBuilder.AlterColumn<Guid>(
            name: "actor_user_id",
            table: "event_logs",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);
    }
}
