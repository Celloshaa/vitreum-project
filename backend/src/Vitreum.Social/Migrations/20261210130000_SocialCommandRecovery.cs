using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Vitreum.Social.Migrations;
[DbContext(typeof(VitreumSocialDbContext))]
[Migration("20261210130000_SocialCommandRecovery")]
internal sealed class SocialCommandRecovery : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE "VitreumSocialOutboundCommands" ADD COLUMN "ResultJson" text NULL, ADD COLUMN "Fingerprint" text NULL, ADD COLUMN "ProviderRequestId" text NULL;
        ALTER TABLE "VitreumSocialInboundEvents" ADD COLUMN "LastAttemptAt" timestamptz NULL, ADD COLUMN "NextAttemptAt" timestamptz NULL;
        """);
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE "VitreumSocialOutboundCommands" DROP COLUMN "ResultJson", DROP COLUMN "Fingerprint", DROP COLUMN "ProviderRequestId";
        ALTER TABLE "VitreumSocialInboundEvents" DROP COLUMN "LastAttemptAt", DROP COLUMN "NextAttemptAt";
        """);
}
