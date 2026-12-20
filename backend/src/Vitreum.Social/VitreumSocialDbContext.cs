using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Vitreum.Social;

[ConnectionStringName("Default")]
public sealed class VitreumSocialDbContext : AbpDbContext<VitreumSocialDbContext>
{
    public VitreumSocialDbContext(DbContextOptions<VitreumSocialDbContext> options)
        : base(options)
    {
    }

    internal DbSet<InstagramConnectAttempt> ConnectAttempts => Set<InstagramConnectAttempt>();

    internal DbSet<InstagramAccountBinding> InstagramAccounts => Set<InstagramAccountBinding>();

    internal DbSet<SocialInboundEvent> InboundEvents => Set<SocialInboundEvent>();

    internal DbSet<SocialOutboundCommand> OutboundCommands => Set<SocialOutboundCommand>();

    internal DbSet<CapabilityMapComment> CapabilityMapComments => Set<CapabilityMapComment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<SocialOutboundCommand>(entity =>
        {
            entity.ToTable("VitreumSocialOutboundCommands");
            entity.ConfigureByConvention();
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TenantId, x.CommandIdentity }).IsUnique().HasDatabaseName("IX_SocialOutbound_Identity");
        });
        modelBuilder.Entity<InstagramConnectAttempt>(entity =>
        {
            entity.ToTable("VitreumInstagramConnectAttempts");
            entity.ConfigureByConvention();
            entity.HasKey(attempt => attempt.Id);
            entity.Property(attempt => attempt.TenantId).IsRequired();
            entity.Property(attempt => attempt.ProviderProfileId).HasMaxLength(128).IsRequired();
            entity.Property(attempt => attempt.ExpectedProviderAccountId).HasMaxLength(128);
            entity.Property(attempt => attempt.ExpectedPlatformUserId).HasMaxLength(256);
            entity.HasIndex(attempt => attempt.TenantId).IsUnique();
        });

        modelBuilder.Entity<CapabilityMapComment>(entity =>
        {
            entity.ToTable("VitreumCapabilityMapComments");
            entity.ConfigureByConvention();
            entity.HasKey(comment => comment.Id);
            entity.Property(comment => comment.TenantId).IsRequired();
            entity.Property(comment => comment.ItemType).HasMaxLength(32).IsRequired();
            entity.Property(comment => comment.ItemId).HasMaxLength(200).IsRequired();
            entity.Property(comment => comment.Body).HasColumnType("text").IsRequired();
            entity.Property(comment => comment.AuthorUserId).IsRequired();
            entity.Property(comment => comment.AuthorLabel).HasMaxLength(160).IsRequired();
            entity.Property(comment => comment.CreatedAtUtc).IsRequired();
            entity.HasIndex(comment => new { comment.TenantId, comment.ItemType, comment.ItemId, comment.CreatedAtUtc, comment.Id })
                .HasDatabaseName("IX_VitreumCapabilityMapComments_Item");
        });

        modelBuilder.Entity<SocialInboundEvent>(entity =>
        {
            entity.ToTable("VitreumSocialInboundEvents");
            entity.ConfigureByConvention();
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Provider).HasMaxLength(32).IsRequired();
            entity.Property(item => item.ProviderEventId).HasMaxLength(256).IsRequired();
            entity.Property(item => item.EventType).HasMaxLength(128).IsRequired();
            entity.Property(item => item.ProviderAccountId).HasMaxLength(128);
            entity.Property(item => item.ObservedAt).IsRequired();
            entity.Property(item => item.ReceivedAt).IsRequired();
            entity.Property(item => item.PayloadSha256).HasMaxLength(64).IsRequired();
            entity.Property(item => item.PayloadBody).HasColumnType("bytea");
            entity.HasIndex(item => new { item.Provider, item.ProviderEventId }).IsUnique();
            entity.HasIndex(item => item.TenantId);
        });

        modelBuilder.Entity<InstagramAccountBinding>(entity =>
        {
            entity.ToTable("VitreumInstagramAccounts");
            entity.ConfigureByConvention();
            entity.HasKey(account => account.Id);
            entity.Property(account => account.TenantId).IsRequired();
            entity.Property(account => account.ProviderProfileId).HasMaxLength(128).IsRequired();
            entity.Property(account => account.ProviderAccountId).HasMaxLength(128).IsRequired();
            entity.Property(account => account.PlatformUserId).HasMaxLength(256).IsRequired();
            entity.Property(account => account.Connected).IsRequired();
            entity.HasIndex(account => account.TenantId).IsUnique();
            entity.HasIndex(account => account.ProviderAccountId).IsUnique();
            entity.HasIndex(account => account.PlatformUserId).IsUnique();
        });
    }
}
