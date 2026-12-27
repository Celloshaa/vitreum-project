using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Admin.Migrations;

[DbContext(typeof(VitreumAdminDbContext))]
[Migration("20261226150000_RemoveCrm")]
internal sealed class RemoveCrm : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE "VitreumAdminSocialActivities" DROP COLUMN "CustomerId";
        DROP INDEX IF EXISTS "IX_AdminSocialActivity_CommentLookup";
        CREATE INDEX "IX_AdminSocialActivity_CommentLookup"
          ON "VitreumAdminSocialActivities" ("TenantId", "AccountBindingId", "PlatformPostId", "ResourceId");
        DROP TABLE "VitreumAdminFollowUps";
        DROP TABLE "VitreumAdminRelationshipFacts";
        DROP TABLE "VitreumAdminCustomers";
        """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
