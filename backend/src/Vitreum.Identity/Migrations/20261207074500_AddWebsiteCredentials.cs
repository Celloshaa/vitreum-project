using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Identity.Migrations;

[DbContext(typeof(VitreumIdentityDbContext))]
[Migration("20261207074500_AddWebsiteCredentials")]
internal sealed class AddWebsiteCredentials : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Username",
            table: "VitreumUsers",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PasswordHash",
            table: "VitreumUsers",
            type: "character varying(512)",
            maxLength: 512,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_VitreumUsers_Username",
            table: "VitreumUsers",
            column: "Username",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_VitreumUsers_Username",
            table: "VitreumUsers");

        migrationBuilder.DropColumn(
            name: "PasswordHash",
            table: "VitreumUsers");

        migrationBuilder.DropColumn(
            name: "Username",
            table: "VitreumUsers");
    }
}
