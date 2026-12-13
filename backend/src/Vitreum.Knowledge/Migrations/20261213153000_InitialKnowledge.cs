using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Knowledge.Migrations;

[DbContext(typeof(VitreumKnowledgeDbContext))]
[Migration("20261213153000_InitialKnowledge")]
internal sealed class InitialKnowledge : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE EXTENSION IF NOT EXISTS vector;

            CREATE TABLE "VitreumBusinessKnowledge" (
              "Id" uuid PRIMARY KEY,
              "TenantId" uuid NOT NULL,
              "KnowledgeKey" varchar(256) NOT NULL,
              "Kind" varchar(32) NOT NULL,
              "Content" text NOT NULL,
              "SourceName" varchar(512) NOT NULL,
              "SourceUri" varchar(2048) NULL,
              "Version" integer NOT NULL,
              "Status" varchar(32) NOT NULL,
              "EffectiveFrom" timestamptz NOT NULL,
              "EffectiveUntil" timestamptz NULL,
              "CreatedAt" timestamptz NOT NULL,
              "UpdatedAt" timestamptz NOT NULL
            );
            CREATE UNIQUE INDEX "IX_BusinessKnowledge_Version"
              ON "VitreumBusinessKnowledge" ("TenantId", "KnowledgeKey", "Version");
            CREATE INDEX "IX_BusinessKnowledge_Effective"
              ON "VitreumBusinessKnowledge" ("TenantId", "Status", "EffectiveFrom", "EffectiveUntil");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TABLE IF EXISTS "VitreumBusinessKnowledge";
            """);
    }
}
