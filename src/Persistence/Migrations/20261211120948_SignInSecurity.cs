using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CompanyScorecard.Persistence.Migrations;

/// <inheritdoc />
public partial class SignInSecurity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "password_change_required",
            table: "users",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateTable(
            name: "sign_in_throttles",
            columns: table => new
            {
                key_hash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                failures = table.Column<List<DateTimeOffset>>(type: "timestamp with time zone[]", nullable: false),
                locked_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sign_in_throttles", x => x.key_hash);
                table.CheckConstraint("ck_sign_in_throttles_key_hash_length", "octet_length(key_hash) = 32");
            });

        migrationBuilder.CreateIndex(
            name: "ix_sign_in_throttles_updated_at",
            table: "sign_in_throttles",
            column: "updated_at");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "sign_in_throttles");

        migrationBuilder.DropColumn(
            name: "password_change_required",
            table: "users");
    }
}
