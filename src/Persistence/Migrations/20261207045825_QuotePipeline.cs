using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CompanyScorecard.Persistence.Migrations;

/// <inheritdoc />
public partial class QuotePipeline : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:CollationDefinition:turkish_icu", "tr-TR,tr-TR,icu,True");

        migrationBuilder.AddColumn<List<string>>(
            name: "tags",
            table: "customers",
            type: "text[]",
            nullable: false,
            defaultValueSql: "'{}'");

        migrationBuilder.CreateTable(
            name: "event_logs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                entity_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                entity_id = table.Column<Guid>(type: "uuid", nullable: false),
                @event = table.Column<string>(name: "event", type: "character varying(50)", maxLength: 50, nullable: false),
                actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                detail = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_event_logs", x => x.id);
                table.ForeignKey(
                    name: "fk_event_logs_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_event_logs_users_actor_user_id",
                    column: x => x.actor_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "quote_number_counters",
            columns: table => new
            {
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                last_number = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_quote_number_counters", x => new { x.organization_id, x.year });
                table.ForeignKey(
                    name: "fk_quote_number_counters_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "quotes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                year = table.Column<int>(type: "integer", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                responsible_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                valid_until = table.Column<DateOnly>(type: "date", nullable: false),
                scope_note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                current_revision = table.Column<int>(type: "integer", nullable: false),
                sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                closed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                closed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                lost_reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                lost_note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                contract_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                last_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_quotes", x => x.id);
                table.CheckConstraint("ck_quotes_amount_range", "amount > 0 AND amount <= 999999999.99");
                table.ForeignKey(
                    name: "fk_quotes_customers_customer_id",
                    column: x => x.customer_id,
                    principalTable: "customers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_quotes_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_quotes_users_closed_by_user_id",
                    column: x => x.closed_by_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_quotes_users_responsible_user_id",
                    column: x => x.responsible_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "quote_revisions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_id = table.Column<Guid>(type: "uuid", nullable: false),
                quote_id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false),
                amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                valid_until = table.Column<DateOnly>(type: "date", nullable: false),
                scope_note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                change_note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_quote_revisions", x => x.id);
                table.ForeignKey(
                    name: "fk_quote_revisions_organizations_organization_id",
                    column: x => x.organization_id,
                    principalTable: "organizations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_quote_revisions_quotes_quote_id",
                    column: x => x.quote_id,
                    principalTable: "quotes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_quote_revisions_users_created_by_user_id",
                    column: x => x.created_by_user_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_event_logs_actor_user_id",
            table: "event_logs",
            column: "actor_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_event_logs_organization_id_entity_type_entity_id",
            table: "event_logs",
            columns: new[] { "organization_id", "entity_type", "entity_id" });

        migrationBuilder.CreateIndex(
            name: "ix_quote_revisions_created_by_user_id",
            table: "quote_revisions",
            column: "created_by_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_quote_revisions_organization_id",
            table: "quote_revisions",
            column: "organization_id");

        migrationBuilder.CreateIndex(
            name: "ux_quote_revisions_quote_id_number",
            table: "quote_revisions",
            columns: new[] { "quote_id", "number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_quotes_closed_by_user_id",
            table: "quotes",
            column: "closed_by_user_id");

        migrationBuilder.CreateIndex(
            name: "ix_quotes_customer_id",
            table: "quotes",
            column: "customer_id");

        migrationBuilder.CreateIndex(
            name: "ix_quotes_organization_id_status_last_changed_at",
            table: "quotes",
            columns: new[] { "organization_id", "status", "last_changed_at" },
            descending: new[] { false, false, true });

        migrationBuilder.CreateIndex(
            name: "ix_quotes_responsible_user_id",
            table: "quotes",
            column: "responsible_user_id");

        migrationBuilder.CreateIndex(
            name: "ux_quotes_organization_id_number",
            table: "quotes",
            columns: new[] { "organization_id", "number" },
            unique: true);

        // Turkish case-insensitive unique customer title per organization (AC-3); EF cannot model an expression index.
        migrationBuilder.Sql(
            "CREATE UNIQUE INDEX ux_customers_organization_id_title_tr ON customers (organization_id, lower(title COLLATE turkish_icu));");

        // Append-only guard in the database (AC-9, BR-3, BR-14): the second layer next to the DbContext guard.
        migrationBuilder.Sql(
            """
            CREATE FUNCTION forbid_append_only_change() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'append-only table %: % is not allowed', TG_TABLE_NAME, TG_OP;
            END;
            $$;
            """);
        foreach (var table in new[] { "quote_revisions", "event_logs" })
        {
            migrationBuilder.Sql(
                $"CREATE TRIGGER trg_{table}_append_only BEFORE UPDATE OR DELETE ON {table} FOR EACH ROW EXECUTE FUNCTION forbid_append_only_change();");
            migrationBuilder.Sql(
                $"CREATE TRIGGER trg_{table}_no_truncate BEFORE TRUNCATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION forbid_append_only_change();");
        }
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP INDEX IF EXISTS ux_customers_organization_id_title_tr;");

        // Dropping the tables drops their triggers; then the shared function.
        migrationBuilder.DropTable(
            name: "event_logs");

        migrationBuilder.DropTable(
            name: "quote_revisions");

        migrationBuilder.Sql("DROP FUNCTION IF EXISTS forbid_append_only_change();");

        migrationBuilder.DropTable(
            name: "quote_number_counters");

        migrationBuilder.DropTable(
            name: "quotes");

        migrationBuilder.DropColumn(
            name: "tags",
            table: "customers");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:CollationDefinition:turkish_icu", "tr-TR,tr-TR,icu,True");
    }
}
