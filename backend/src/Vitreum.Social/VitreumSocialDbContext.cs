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

    internal DbSet<ProviderApiKey> ProviderApiKeys => Set<ProviderApiKey>();

    internal DbSet<UserProviderConnection> UserProviderConnections => Set<UserProviderConnection>();

    internal DbSet<InstagramConnectAttempt> ConnectAttempts => Set<InstagramConnectAttempt>();

    internal DbSet<AccountBinding> AccountBindings => Set<AccountBinding>();

    internal DbSet<AdvancedSettings> AdvancedSettings => Set<AdvancedSettings>();

    internal DbSet<AdvancedProfile> AdvancedProfiles => Set<AdvancedProfile>();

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
            entity.Property(x => x.BindingId);
            entity.Property(x => x.BindingGeneration);
            entity.Property(x => x.AuthorizedCommand).HasColumnType("jsonb");
            entity.HasIndex(x => new { x.TenantId, x.CommandIdentity }).IsUnique().HasDatabaseName("IX_SocialOutbound_Identity");
            entity.HasIndex(x => new { x.TenantId, x.BindingId, x.BindingGeneration })
                .HasDatabaseName("IX_SocialOutbound_Binding");
            entity.HasIndex(x => new { x.TenantId, x.BindingId, x.ResourceId })
                .HasDatabaseName("IX_SocialOutbound_Resource");
        });
        modelBuilder.Entity<InstagramConnectAttempt>(entity =>
        {
            entity.ToTable("VitreumInstagramConnectAttempts");
            entity.ConfigureByConvention();
            entity.HasKey(attempt => attempt.Id);
            entity.Property(attempt => attempt.TenantId).IsRequired();
            entity.Property(attempt => attempt.OwnerUserId).IsRequired();
            entity.Property(attempt => attempt.ApiKeyId).IsRequired();
            entity.Property(attempt => attempt.ProviderProfileId).HasMaxLength(128).IsRequired();
            entity.Property(attempt => attempt.ConnectionId).HasMaxLength(256);
            entity.Property(attempt => attempt.ExpectedProviderAccountId).HasMaxLength(128);
            entity.Property(attempt => attempt.ExpectedPlatformUserId).HasMaxLength(256);
            entity.HasIndex(attempt => new { attempt.TenantId, attempt.OwnerUserId }).IsUnique();
            entity
                .HasOne<ProviderApiKey>()
                .WithMany()
                .HasForeignKey(attempt => attempt.ApiKeyId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProviderApiKey>(entity =>
        {
            entity.ToTable("VitreumProviderApiKeys");
            entity.ConfigureByConvention();
            entity.HasKey(key => key.Id);
            entity.Property(key => key.Provider).HasColumnType("text").IsRequired();
            entity.Property(key => key.Alias).HasColumnType("text").IsRequired();
            entity.Property(key => key.SecretReference).HasColumnType("text").IsRequired();
            entity.Property(key => key.WebhookSecretReference).HasColumnType("text").IsRequired();
            entity.HasIndex(key => new { key.Provider, key.Alias }).IsUnique();
        });

        modelBuilder.Entity<UserProviderConnection>(entity =>
        {
            entity.ToTable("VitreumUserProviderConnections");
            entity.ConfigureByConvention();
            entity.HasKey(connection => connection.Id);
            entity.Property(connection => connection.TenantId).IsRequired();
            entity.Property(connection => connection.UserId).IsRequired();
            entity.Property(connection => connection.ApiKeyId).IsRequired();
            entity.Property(connection => connection.Provider).HasColumnType("text").IsRequired();
            entity.Property(connection => connection.Platform).HasColumnType("text").IsRequired();
            entity.HasIndex(connection => new { connection.TenantId, connection.UserId, connection.Provider, connection.Platform })
                .IsUnique();
            entity
                .HasOne<ProviderApiKey>()
                .WithMany()
                .HasForeignKey(connection => connection.ApiKeyId)
                .OnDelete(DeleteBehavior.Restrict);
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
            entity.Property(item => item.ApiKeyId);
            entity.Property(item => item.Provider).HasMaxLength(32).IsRequired();
            entity.Property(item => item.ProviderEventId).HasMaxLength(256).IsRequired();
            entity.Property(item => item.EventType).HasMaxLength(128).IsRequired();
            entity.Property(item => item.ProviderAccountId).HasMaxLength(128);
            entity.Property(item => item.ObservedAt).IsRequired();
            entity.Property(item => item.ReceivedAt).IsRequired();
            entity.Property(item => item.PayloadSha256).HasMaxLength(64).IsRequired();
            entity.Property(item => item.PayloadBody).HasColumnType("bytea");
            entity.HasIndex(item => new { item.Provider, item.ApiKeyId, item.ProviderEventId }).IsUnique();
            entity.HasIndex(item => item.TenantId);
            entity
                .HasOne<ProviderApiKey>()
                .WithMany()
                .HasForeignKey(item => item.ApiKeyId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AccountBinding>(entity =>
        {
            entity.ToTable("VitreumInstagramAccounts");
            entity.ConfigureByConvention();
            entity.HasKey(account => account.Id);
            entity.Property(account => account.TenantId).IsRequired();
            entity.Property(account => account.OwnerUserId);
            entity.Property(account => account.UserProviderConnectionId);
            entity.Property(account => account.ProviderProfileId).HasMaxLength(128).IsRequired();
            entity.Property(account => account.ProviderAccountId).HasMaxLength(128).IsRequired();
            entity.Property(account => account.PlatformUserId).HasMaxLength(256).IsRequired();
            entity.Property(account => account.Username).HasColumnType("text");
            entity.Property(account => account.Connected).IsRequired();
            entity.Property(account => account.NativeIdentityNamespace).HasColumnType("text").IsRequired();
            entity.Property(account => account.VerifiedNativeAccountId).HasColumnType("text");
            entity.Property(account => account.AuthorizationGeneration).IsRequired();
            entity.Property(account => account.HealthCode).HasColumnType("text");
            entity.Property(account => account.IssuesJson).HasColumnType("jsonb");
            entity.Property(account => account.SourceEventId).HasColumnType("text");
            entity.HasOne<UserProviderConnection>()
                .WithMany()
                .HasForeignKey(account => account.UserProviderConnectionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(account => new { account.UserProviderConnectionId, account.ProviderAccountId }).IsUnique();
            entity.HasIndex(account => new { account.TenantId, account.OwnerUserId, account.UserProviderConnectionId });
            entity.HasIndex(account => new { account.UserProviderConnectionId, account.PlatformUserId });
        });

        modelBuilder.Entity<AdvancedSettings>(entity =>
        {
            entity.ToTable("VitreumAdvancedSettings");
            entity.HasKey(settings => new { settings.TenantId, settings.UserId });
            entity.Property(settings => settings.TenantId).IsRequired();
            entity.Property(settings => settings.UserId).IsRequired();
            entity.Property(settings => settings.Active).IsRequired();
        });

        modelBuilder.Entity<AdvancedProfile>(entity =>
        {
            entity.ToTable("VitreumAdvancedProfiles");
            entity.HasKey(profile => profile.Id);
            entity.Property(profile => profile.TenantId).IsRequired();
            entity.Property(profile => profile.UserId).IsRequired();
            entity.Property(profile => profile.VerifiedInstagramUserId).HasColumnType("text").IsRequired();
            entity.Property(profile => profile.Username).HasColumnType("text");
            entity.Property(profile => profile.ProfileReference).HasColumnType("text").IsRequired();
            entity.Property(profile => profile.CheckState).HasColumnType("text").IsRequired();
            entity.Property(profile => profile.CheckReason).HasColumnType("text");
            entity.Property(profile => profile.CheckOccurredAt);
            entity.Property(profile => profile.CheckSourceId).HasColumnType("text");
            entity.HasIndex(profile => new { profile.TenantId, profile.UserId, profile.VerifiedInstagramUserId })
                .IsUnique()
                .HasDatabaseName("IX_VitreumAdvancedProfiles_Identity");
        });
    }
}
