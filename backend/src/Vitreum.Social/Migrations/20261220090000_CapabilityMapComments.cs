using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Social.Migrations;

[DbContext(typeof(VitreumSocialDbContext))]
[Migration("20261220090000_CapabilityMapComments")]
internal sealed class CapabilityMapComments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE "VitreumCapabilityMapComments" (
                "Id" uuid NOT NULL,
                "TenantId" uuid NOT NULL,
                "ItemType" character varying(32) NOT NULL,
                "ItemId" character varying(200) NOT NULL,
                "Body" text NOT NULL,
                "AuthorUserId" uuid NOT NULL,
                "AuthorLabel" character varying(160) NOT NULL,
                "CreatedAtUtc" timestamp with time zone NOT NULL,
                CONSTRAINT "PK_VitreumCapabilityMapComments" PRIMARY KEY ("Id")
            );
            CREATE INDEX "IX_VitreumCapabilityMapComments_Item"
              ON "VitreumCapabilityMapComments" ("TenantId", "ItemType", "ItemId", "CreatedAtUtc", "Id");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP TABLE "VitreumCapabilityMapComments";""");
    }
}
