using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace Vitreum.Social.Migrations;
[DbContext(typeof(VitreumSocialDbContext))]
[Migration("20261226160000_E07BindingAuthorizedCommand")]
internal sealed class E07BindingAuthorizedCommand : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE "VitreumSocialOutboundCommands"
          ADD COLUMN "BindingId" uuid NULL,
          ADD COLUMN "BindingGeneration" bigint NULL,
          ADD COLUMN "AuthorizedCommand" jsonb NULL;
        CREATE INDEX "IX_SocialOutbound_Binding"
          ON "VitreumSocialOutboundCommands" ("TenantId", "BindingId", "BindingGeneration");
        CREATE INDEX "IX_SocialOutbound_Resource"
          ON "VitreumSocialOutboundCommands" ("TenantId", "BindingId", "ResourceId");
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP INDEX "IX_SocialOutbound_Resource";
        DROP INDEX "IX_SocialOutbound_Binding";
        ALTER TABLE "VitreumSocialOutboundCommands"
          DROP COLUMN "AuthorizedCommand",
          DROP COLUMN "BindingGeneration",
          DROP COLUMN "BindingId";
        """);
}
