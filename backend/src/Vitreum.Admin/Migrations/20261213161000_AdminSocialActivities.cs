using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Admin.Migrations;

[DbContext(typeof(VitreumAdminDbContext))]
[Migration("20261213161000_AdminSocialActivities")]
internal sealed class AdminSocialActivities : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE "VitreumAdminConversations"
            ADD COLUMN "ProviderStandby" boolean NOT NULL DEFAULT false,
            ADD COLUMN "ProviderControlChangedAt" timestamptz NULL;
        CREATE TABLE "VitreumAdminSocialActivities" (
            "Id" uuid PRIMARY KEY,
            "TenantId" uuid NOT NULL,
            "AccountBindingId" uuid NOT NULL,
            "CustomerId" uuid NULL REFERENCES "VitreumAdminCustomers" ("Id") ON DELETE CASCADE,
            "DeliveryId" text NOT NULL,
            "Kind" integer NOT NULL,
            "ResourceId" text NULL,
            "PlatformPostId" text NULL,
            "ConversationId" text NULL,
            "Text" text NULL,
            "ReactionEmoji" text NULL,
            "ReferralReference" text NULL,
            "ReferralSource" text NULL,
            "OccurredAt" timestamptz NOT NULL
        );
        CREATE UNIQUE INDEX "IX_AdminSocialActivity_Delivery" ON "VitreumAdminSocialActivities" ("TenantId", "DeliveryId");
        CREATE INDEX "IX_AdminSocialActivity_Customer" ON "VitreumAdminSocialActivities" ("TenantId", "CustomerId", "OccurredAt");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            DROP TABLE "VitreumAdminSocialActivities";
            ALTER TABLE "VitreumAdminConversations"
                DROP COLUMN "ProviderStandby", DROP COLUMN "ProviderControlChangedAt";
            """);
}
