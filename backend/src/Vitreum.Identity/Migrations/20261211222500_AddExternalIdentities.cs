using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Identity.Migrations;

[DbContext(typeof(VitreumIdentityDbContext))]
[Migration("20261211222500_AddExternalIdentities")]
internal sealed class AddExternalIdentities : Migration
{
    private static readonly string[] ProviderSubjectColumns = ["Provider", "Subject"];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VitreumExternalIdentities",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Provider = table.Column<string>(
                    type: "character varying(64)",
                    maxLength: 64,
                    nullable: false),
                Subject = table.Column<string>(
                    type: "character varying(255)",
                    maxLength: 255,
                    nullable: false),
                Email = table.Column<string>(
                    type: "character varying(320)",
                    maxLength: 320,
                    nullable: true),
                EmailVerified = table.Column<bool>(type: "boolean", nullable: false),
                DisplayName = table.Column<string>(
                    type: "character varying(256)",
                    maxLength: 256,
                    nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VitreumExternalIdentities", identity => identity.Id);
                table.ForeignKey(
                    name: "FK_VitreumExternalIdentities_VitreumUsers_UserId",
                    column: identity => identity.UserId,
                    principalTable: "VitreumUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_VitreumExternalIdentities_UserId",
            table: "VitreumExternalIdentities",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_VitreumExternalIdentities_Provider_Subject",
            table: "VitreumExternalIdentities",
            columns: ProviderSubjectColumns,
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "VitreumExternalIdentities");
    }
}
