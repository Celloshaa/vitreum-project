using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Admin.Migrations;

[DbContext(typeof(VitreumAdminDbContext))]
[Migration("20261227110000_E11Handoff")]
internal sealed class E11Handoff : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE "VitreumConversations"
          ADD COLUMN "HandoffReason" text NULL,
          ADD COLUMN "HandoffSourceMessageId" uuid NULL,
          ADD COLUMN "HandoffAt" timestamptz NULL,
          ADD COLUMN "HandoffState" text NULL;

        CREATE INDEX "IX_VitreumConversations_OpenHandoff"
          ON "VitreumConversations" ("TenantId", "OwnerUserId")
          WHERE "HandoffState" = 'open';
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP INDEX IF EXISTS "IX_VitreumConversations_OpenHandoff";
        ALTER TABLE "VitreumConversations"
          DROP COLUMN IF EXISTS "HandoffState",
          DROP COLUMN IF EXISTS "HandoffAt",
          DROP COLUMN IF EXISTS "HandoffSourceMessageId",
          DROP COLUMN IF EXISTS "HandoffReason";
        """);
}
