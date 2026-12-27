using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Admin.Migrations;

[DbContext(typeof(VitreumAdminDbContext))]
[Migration("20261226170000_E07PostObservation")]
internal sealed class E07PostObservation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE "VitreumConversationPostObservations" (
          "Id" uuid NOT NULL,
          "TenantId" uuid NOT NULL,
          "OwnerUserId" uuid NOT NULL,
          "BindingId" uuid NOT NULL,
          "BindingGeneration" bigint NOT NULL,
          "Platform" text NOT NULL,
          "PostId" text NOT NULL,
          "SourceId" text NOT NULL,
          "SourceVersion" text NULL,
          "Caption" text NULL,
          "MediaJson" jsonb NOT NULL,
          "ObservedAt" timestamptz NOT NULL,
          "Unavailable" boolean NOT NULL DEFAULT false,
          "UnavailableReason" text NULL,
          "UpdatedAt" timestamptz NOT NULL,
          CONSTRAINT "PK_VitreumConversationPostObservations" PRIMARY KEY ("Id")
        );
        CREATE UNIQUE INDEX "UX_VitreumConversationPostObservations_Scope"
          ON "VitreumConversationPostObservations"
          ("TenantId", "OwnerUserId", "BindingId", "BindingGeneration", "Platform", "PostId");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE IF EXISTS "VitreumConversationPostObservations";
        """);
}
