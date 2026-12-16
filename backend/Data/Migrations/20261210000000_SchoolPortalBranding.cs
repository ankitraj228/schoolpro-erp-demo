using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SchoolPro.Api.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261210000000_SchoolPortalBranding")]
public sealed class SchoolPortalBranding : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Hostname",
            table: "Schools",
            type: "character varying(253)",
            maxLength: 253,
            nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "PhotoUrl",
            table: "Schools",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);
        migrationBuilder.CreateIndex(
            name: "IX_Schools_Hostname",
            table: "Schools",
            column: "Hostname",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Schools_Hostname", table: "Schools");
        migrationBuilder.DropColumn(name: "Hostname", table: "Schools");
        migrationBuilder.DropColumn(name: "PhotoUrl", table: "Schools");
    }
}
