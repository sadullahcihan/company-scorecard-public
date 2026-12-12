using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CompanyScorecard.Persistence.Migrations;

/// <inheritdoc />
public partial class UserAdministration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "access_version",
            table: "users",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.AddColumn<string>(
            name: "email_key",
            table: "users",
            type: "character varying(320)",
            maxLength: 320,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "status",
            table: "users",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "Active");

        // The key of every existing account (ICU-root lower-casing equals .NET's invariant lower-casing for ASCII, the only
        // addresses that exist). Two addresses that differ only in letter case make the unique index below fail: the
        // migration never merges accounts and never skips the index (spec 0012, requirement 4; plan R5).
        migrationBuilder.Sql("UPDATE users SET email_key = lower(btrim(email) COLLATE \"und-x-icu\");");

        migrationBuilder.CreateIndex(
            name: "ix_users_email_key",
            table: "users",
            column: "email_key",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_users_email_key",
            table: "users");

        migrationBuilder.DropColumn(
            name: "access_version",
            table: "users");

        migrationBuilder.DropColumn(
            name: "email_key",
            table: "users");

        migrationBuilder.DropColumn(
            name: "status",
            table: "users");
    }
}
