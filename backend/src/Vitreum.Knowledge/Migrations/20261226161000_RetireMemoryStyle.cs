using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Knowledge.Migrations;

[DbContext(typeof(VitreumKnowledgeDbContext))]
[Migration("20261226161000_RetireMemoryStyle")]
internal sealed class RetireMemoryStyle : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
              IF to_regclass('"MemoryState"') IS NOT NULL
                 AND EXISTS (
                   SELECT 1
                   FROM information_schema.columns
                   WHERE table_name = 'MemoryState' AND column_name = 'Style'
                 ) THEN
                IF to_regclass('"VitreumPersonalization"') IS NOT NULL
                   AND to_regclass('"VitreumUsers"') IS NOT NULL THEN
                  INSERT INTO "VitreumPersonalization"
                    ("TenantId", "UserId", "ResponseInstruction", "ToneKey", "Warmth", "Enthusiasm", "HeadersAndLists", "Emoji", "Channels", "UpdatedAt")
                  SELECT
                    s."TenantId",
                    u."Id",
                    NULL,
                    CASE s."Style"
                      WHEN 'formal' THEN 'formal'
                      WHEN 'casual' THEN 'casual'
                      WHEN 'concise' THEN 'concise'
                      ELSE 'match'
                    END,
                    NULL, NULL, NULL, NULL, '[]'::jsonb, now()
                  FROM "MemoryState" s
                  INNER JOIN "VitreumUsers" u ON u."TenantId" = s."TenantId"
                  ON CONFLICT ("TenantId", "UserId") DO NOTHING;
                END IF;
                ALTER TABLE "MemoryState" DROP CONSTRAINT IF EXISTS "CK_MemoryState_Style";
                ALTER TABLE "MemoryState" DROP COLUMN IF EXISTS "Style";
              END IF;
            END $$;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "MemoryState"
              ADD COLUMN IF NOT EXISTS "Style" varchar(16) NOT NULL DEFAULT 'match';
            ALTER TABLE "MemoryState"
              ADD CONSTRAINT "CK_MemoryState_Style"
              CHECK ("Style" IN ('match','formal','casual','concise'));
            """);
    }
}
