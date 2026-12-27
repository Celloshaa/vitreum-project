using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Knowledge.Migrations;

[DbContext(typeof(VitreumKnowledgeDbContext))]
[Migration("20261226163000_CurrentBusinessMemory")]
internal sealed class CurrentBusinessMemory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "MemoryItem"
              ADD COLUMN "Statement" text NULL,
              ADD COLUMN "OriginOwnerId" uuid NULL,
              ADD COLUMN "OriginClientMessageId" uuid NULL,
              ADD COLUMN "LegacyKind" text NULL,
              ADD COLUMN "LegacyKey" text NULL,
              ADD COLUMN "LegacyEffectiveFrom" timestamptz NULL,
              ADD COLUMN "LegacyEffectiveUntil" timestamptz NULL,
              ADD COLUMN "LegacyStatus" text NULL,
              ADD COLUMN "LegacySourceName" text NULL,
              ADD COLUMN "LegacySourceUri" text NULL;

            UPDATE "MemoryItem" i
            SET
              "Statement" = v."Statement",
              "UpdatedAt" = v."UpdatedAt",
              "OriginOwnerId" = v."OriginOwnerId",
              "OriginClientMessageId" = v."OriginClientMessageId",
              "LegacyKind" = v."LegacyKind",
              "LegacyKey" = v."LegacyKey",
              "LegacyEffectiveFrom" = v."LegacyEffectiveFrom",
              "LegacyEffectiveUntil" = v."LegacyEffectiveUntil",
              "LegacyStatus" = v."LegacyStatus",
              "LegacySourceName" = v."LegacySourceName",
              "LegacySourceUri" = v."LegacySourceUri"
            FROM "MemoryVersion" v
            WHERE v."TenantId" = i."TenantId"
              AND v."ItemId" = i."ItemId"
              AND v."VersionId" = i."CurrentVersionId";

            DROP INDEX IF EXISTS "IX_MemoryItem_ActiveList";
            CREATE INDEX "IX_MemoryItem_ActiveList"
              ON "MemoryItem" ("TenantId", "UpdatedAt" DESC, "ItemId");

            CREATE TABLE "MemoryItemMedia" (
              "TenantId" uuid NOT NULL,
              "ItemId" uuid NOT NULL,
              "MediaId" uuid NOT NULL,
              PRIMARY KEY ("TenantId", "ItemId", "MediaId"),
              CONSTRAINT "FK_MemoryItemMedia_Item" FOREIGN KEY ("TenantId", "ItemId")
                REFERENCES "MemoryItem" ("TenantId", "ItemId") ON DELETE CASCADE
            );
            CREATE INDEX "IX_MemoryItemMedia_Media"
              ON "MemoryItemMedia" ("TenantId", "MediaId");

            INSERT INTO "MemoryItemMedia" ("TenantId", "ItemId", "MediaId")
            SELECT i."TenantId", i."ItemId", vi."MediaId"
            FROM "MemoryVersionImage" vi
            INNER JOIN "MemoryItem" i
              ON i."TenantId" = vi."TenantId"
             AND i."ItemId" = vi."ItemId"
             AND i."CurrentVersionId" = vi."VersionId";

            CREATE TABLE "MemoryTextVector_Current" (
              "TenantId" uuid NOT NULL,
              "ItemId" uuid NOT NULL,
              "Profile" text NOT NULL,
              "Embedding" vector NOT NULL,
              CONSTRAINT "PK_MemoryTextVector_Current" PRIMARY KEY ("TenantId", "ItemId"),
              CONSTRAINT "FK_MemoryTextVector_Current_Item" FOREIGN KEY ("TenantId", "ItemId")
                REFERENCES "MemoryItem" ("TenantId", "ItemId") ON DELETE CASCADE,
              CONSTRAINT "CK_MemoryTextVector_Current_Profile"
                CHECK (NULLIF(BTRIM("Profile"), '') IS NOT NULL)
            );

            INSERT INTO "MemoryTextVector_Current" ("TenantId", "ItemId", "Profile", "Embedding")
            SELECT i."TenantId", i."ItemId", tv."Profile", tv."Embedding"
            FROM "MemoryTextVector" tv
            INNER JOIN "MemoryItem" i
              ON i."TenantId" = tv."TenantId"
             AND i."CurrentVersionId" = tv."VersionId";

            DROP TABLE "MemoryTextVector";
            DROP TABLE "MemoryVersionImage";

            ALTER TABLE "MemoryTextVector_Current" RENAME TO "MemoryTextVector";
            ALTER TABLE "MemoryTextVector"
              RENAME CONSTRAINT "PK_MemoryTextVector_Current" TO "PK_MemoryTextVector";
            ALTER TABLE "MemoryTextVector"
              RENAME CONSTRAINT "FK_MemoryTextVector_Current_Item" TO "FK_MemoryTextVector_Item";
            ALTER TABLE "MemoryTextVector"
              RENAME CONSTRAINT "CK_MemoryTextVector_Current_Profile" TO "CK_MemoryTextVector_Profile";
            CREATE INDEX "IX_MemoryTextVector_Profile"
              ON "MemoryTextVector" ("TenantId", "Profile");

            ALTER TABLE "MemoryItem"
              DROP CONSTRAINT IF EXISTS "FK_MemoryItem_CurrentVersion";
            ALTER TABLE "MemoryItem"
              DROP COLUMN "CurrentVersionId";
            DROP TABLE "MemoryVersion";

            INSERT INTO "MemoryState" ("TenantId")
            SELECT DISTINCT "TenantId" FROM "MemoryItem"
            ON CONFLICT ("TenantId") DO NOTHING;

            ALTER TABLE "MemoryState"
              DROP CONSTRAINT IF EXISTS "CK_MemoryState_Revision";
            ALTER TABLE "MemoryState"
              DROP COLUMN IF EXISTS "Revision";

            DELETE FROM "MemoryItem" WHERE "Statement" IS NULL;

            ALTER TABLE "MemoryItem"
              ALTER COLUMN "Statement" SET NOT NULL,
              ADD CONSTRAINT "CK_MemoryItem_Statement"
                CHECK (NULLIF(BTRIM("Statement"), '') IS NOT NULL),
              ADD CONSTRAINT "CK_MemoryItem_Origin"
                CHECK (("OriginOwnerId" IS NULL) = ("OriginClientMessageId" IS NULL));
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException(
            "The E06 current-only cutover is forward-repair only after current values are written.");
}
