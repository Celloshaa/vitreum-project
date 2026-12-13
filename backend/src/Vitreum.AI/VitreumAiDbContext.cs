using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Vitreum.AI;

[ConnectionStringName("Default")]
public sealed class VitreumAiDbContext : AbpDbContext<VitreumAiDbContext>
{
    public VitreumAiDbContext(DbContextOptions<VitreumAiDbContext> options) : base(options) { }

    internal DbSet<AiUsageLedger> UsageLedger => Set<AiUsageLedger>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AiUsageLedger>(entity =>
        {
            entity.ToTable("VitreumAiUsageLedger");
            entity.ConfigureByConvention();
            entity.HasKey(item => item.Id);
            entity.Property(item => item.ActorKind).HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(item => item.Flow).HasMaxLength(128).IsRequired();
            entity.Property(item => item.ResourceId).HasMaxLength(256);
            entity.Property(item => item.LogicalModel).HasMaxLength(128).IsRequired();
            entity.Property(item => item.CorrelationId).HasMaxLength(256);
            entity.Property(item => item.Modality).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(item => item.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(item => item.ExecutionSource).HasConversion<string>().HasMaxLength(32);
            entity.Property(item => item.Provider).HasMaxLength(64);
            entity.Property(item => item.ProviderModel).HasMaxLength(256);
            entity.Property(item => item.ProviderRequestId).HasMaxLength(256);
            entity.Property(item => item.ProviderCost).HasPrecision(20, 8);
            entity.Property(item => item.CacheKeyHash).HasMaxLength(64);
            entity.Property(item => item.MeterVersion).HasMaxLength(32).IsRequired();
            entity.Property(item => item.FailureCode).HasMaxLength(128);
            entity.HasIndex(item => item.StartedAt);
            entity.HasIndex(item => new { item.TenantId, item.StartedAt });
            entity.HasIndex(item => new { item.VitreumUserId, item.StartedAt });
            entity.HasIndex(item => new { item.Flow, item.StartedAt });
            entity.HasIndex(item => new { item.Status, item.StartedAt });
        });
    }
}
