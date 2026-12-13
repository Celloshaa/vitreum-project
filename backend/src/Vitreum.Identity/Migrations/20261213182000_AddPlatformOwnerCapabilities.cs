using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Identity.Migrations;

[DbContext(typeof(VitreumIdentityDbContext))]
[Migration("20261213182000_AddPlatformOwnerCapabilities")]
internal sealed class AddPlatformOwnerCapabilities : Migration
{
    private static readonly string[] GrantIdentityColumns = ["UserId", "Capability"];
    private static readonly string[] AuditLookupColumns = ["UserId", "Capability", "OccurredAt"];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "VitreumUserCapabilityGrants",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Capability = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                GrantedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                GrantedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                GrantSource = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VitreumUserCapabilityGrants", grant => grant.Id);
                table.ForeignKey(
                    name: "FK_VitreumUserCapabilityGrants_VitreumUsers_UserId",
                    column: grant => grant.UserId,
                    principalTable: "VitreumUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_VitreumUserCapabilityGrants_VitreumUsers_GrantedByUserId",
                    column: grant => grant.GrantedByUserId,
                    principalTable: "VitreumUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "VitreumUserCapabilityAudits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Capability = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Action = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                Source = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VitreumUserCapabilityAudits", audit => audit.Id);
                table.ForeignKey(
                    name: "FK_VitreumUserCapabilityAudits_VitreumUsers_UserId",
                    column: audit => audit.UserId,
                    principalTable: "VitreumUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_VitreumUserCapabilityAudits_VitreumUsers_ActorUserId",
                    column: audit => audit.ActorUserId,
                    principalTable: "VitreumUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "IX_VitreumUserCapabilityGrants_GrantedByUserId",
            table: "VitreumUserCapabilityGrants",
            column: "GrantedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_VitreumUserCapabilityGrants_UserId_Capability",
            table: "VitreumUserCapabilityGrants",
            columns: GrantIdentityColumns,
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_VitreumUserCapabilityAudits_ActorUserId",
            table: "VitreumUserCapabilityAudits",
            column: "ActorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_VitreumUserCapabilityAudits_OccurredAt",
            table: "VitreumUserCapabilityAudits",
            column: "OccurredAt");

        migrationBuilder.CreateIndex(
            name: "IX_VitreumUserCapabilityAudits_UserId",
            table: "VitreumUserCapabilityAudits",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_VitreumUserCapabilityAudits_UserId_Capability_OccurredAt",
            table: "VitreumUserCapabilityAudits",
            columns: AuditLookupColumns);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "VitreumUserCapabilityAudits");
        migrationBuilder.DropTable(name: "VitreumUserCapabilityGrants");
    }
}
