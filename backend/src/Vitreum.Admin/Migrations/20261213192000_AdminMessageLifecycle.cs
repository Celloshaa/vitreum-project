using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vitreum.Admin.Migrations;

[DbContext(typeof(VitreumAdminDbContext))]
[Migration("20261213192000_AdminMessageLifecycle")]
internal sealed class AdminMessageLifecycle : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE "VitreumAdminMessages"
            ADD COLUMN "ProviderContentChangedAt" timestamptz NULL,
            ADD COLUMN "ProviderDeletedAt" timestamptz NULL,
            ADD COLUMN "ProviderReadAt" timestamptz NULL;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE "VitreumAdminMessages"
            DROP COLUMN "ProviderContentChangedAt",
            DROP COLUMN "ProviderDeletedAt",
            DROP COLUMN "ProviderReadAt";
        """);
}
