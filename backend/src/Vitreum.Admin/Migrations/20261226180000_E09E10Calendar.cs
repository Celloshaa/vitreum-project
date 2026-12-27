using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Admin.Migrations;

[DbContext(typeof(VitreumAdminDbContext))]
[Migration("20261226180000_E09E10Calendar")]
internal sealed class E09E10Calendar : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE "VitreumCalendarConnections" (
          "TenantId" uuid NOT NULL,
          "UserId" uuid NOT NULL,
          "GoogleSubject" text NOT NULL,
          "GrantedScopes" text[] NOT NULL,
          "ProtectedRefreshToken" text NULL,
          "AppCalendarId" text NULL,
          "CalendarCreateOperationId" uuid NULL,
          CONSTRAINT "PK_VitreumCalendarConnections" PRIMARY KEY ("TenantId", "UserId")
        );

        CREATE TABLE "VitreumCalendarOperations" (
          "Id" uuid NOT NULL,
          "TenantId" uuid NOT NULL,
          "OwnerUserId" uuid NOT NULL,
          "SourceTurnId" uuid NULL,
          "StepIndex" integer NULL,
          "Kind" text NOT NULL,
          "AuthorizedCommand" jsonb NOT NULL,
          "CalendarId" text NULL,
          "EventId" text NULL,
          "ExpectedETag" text NULL,
          "State" text NOT NULL,
          "ParentOperationId" uuid NULL,
          "OriginConversationId" uuid NULL,
          "OriginMessageId" uuid NULL,
          CONSTRAINT "PK_VitreumCalendarOperations" PRIMARY KEY ("Id")
        );

        CREATE UNIQUE INDEX "UX_VitreumCalendarConnections_User"
          ON "VitreumCalendarConnections" ("TenantId", "UserId");
        CREATE UNIQUE INDEX "UX_VitreumCalendarOperations_TurnStep"
          ON "VitreumCalendarOperations" ("TenantId", "OwnerUserId", "SourceTurnId", "StepIndex")
          WHERE "SourceTurnId" IS NOT NULL AND "StepIndex" IS NOT NULL;
        CREATE INDEX "IX_VitreumCalendarOperations_Event"
          ON "VitreumCalendarOperations" ("TenantId", "OwnerUserId", "EventId")
          WHERE "EventId" IS NOT NULL;
        CREATE INDEX "IX_VitreumCalendarOperations_Kind"
          ON "VitreumCalendarOperations" ("TenantId", "OwnerUserId", "Kind");
        CREATE INDEX "IX_VitreumCalendarOperations_Parent"
          ON "VitreumCalendarOperations" ("ParentOperationId")
          WHERE "ParentOperationId" IS NOT NULL;
        CREATE INDEX "IX_VitreumCalendarOperations_Origin"
          ON "VitreumCalendarOperations" ("TenantId", "OriginConversationId")
          WHERE "OriginConversationId" IS NOT NULL;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE IF EXISTS "VitreumCalendarOperations";
        DROP TABLE IF EXISTS "VitreumCalendarConnections";
        """);
}
