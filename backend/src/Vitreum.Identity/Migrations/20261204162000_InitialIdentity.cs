using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Identity.Migrations;

[DbContext(typeof(VitreumIdentityDbContext))]
[Migration("20261204162000_InitialIdentity")]
internal sealed class InitialIdentity : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VitreumUsers",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VitreumUsers", user => user.Id);
            });

        migrationBuilder.CreateTable(
            name: "VitreumProductSessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VitreumProductSessions", session => session.Id);
                table.ForeignKey(
                    name: "FK_VitreumProductSessions_VitreumUsers_UserId",
                    column: session => session.UserId,
                    principalTable: "VitreumUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_VitreumProductSessions_UserId",
            table: "VitreumProductSessions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_VitreumUsers_TenantId",
            table: "VitreumUsers",
            column: "TenantId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "VitreumProductSessions");
        migrationBuilder.DropTable(name: "VitreumUsers");
    }
}
