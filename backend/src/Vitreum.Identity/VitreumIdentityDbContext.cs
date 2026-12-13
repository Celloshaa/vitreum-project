using Microsoft.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace Vitreum.Identity;

[ConnectionStringName("Default")]
public sealed class VitreumIdentityDbContext : AbpDbContext<VitreumIdentityDbContext>
{
    public VitreumIdentityDbContext(DbContextOptions<VitreumIdentityDbContext> options)
        : base(options)
    {
    }

    internal DbSet<VitreumUser> Users => Set<VitreumUser>();

    internal DbSet<ProductSession> Sessions => Set<ProductSession>();

    internal DbSet<ExternalIdentity> ExternalIdentities => Set<ExternalIdentity>();

    internal DbSet<UserCapabilityGrant> CapabilityGrants => Set<UserCapabilityGrant>();

    internal DbSet<UserCapabilityAudit> CapabilityAudits => Set<UserCapabilityAudit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<VitreumUser>(entity =>
        {
            entity.ToTable("VitreumUsers");
            entity.ConfigureByConvention();
            entity.HasKey(user => user.Id);
            entity.Property(user => user.TenantId).IsRequired();
            entity.Property(user => user.Username).HasMaxLength(100);
            entity.Property(user => user.PasswordHash).HasMaxLength(512);
            entity.HasIndex(user => user.TenantId);
            entity.HasIndex(user => user.Username).IsUnique();
        });

        modelBuilder.Entity<ExternalIdentity>(entity =>
        {
            entity.ToTable("VitreumExternalIdentities");
            entity.ConfigureByConvention();
            entity.HasKey(identity => identity.Id);
            entity.Property(identity => identity.UserId).IsRequired();
            entity.Property(identity => identity.Provider).HasMaxLength(64).IsRequired();
            entity.Property(identity => identity.Subject).HasMaxLength(255).IsRequired();
            entity.Property(identity => identity.Email).HasMaxLength(320);
            entity.Property(identity => identity.DisplayName).HasMaxLength(256);
            entity.HasIndex(identity => identity.UserId);
            entity.HasIndex(identity => new { identity.Provider, identity.Subject }).IsUnique();
            entity
                .HasOne<VitreumUser>()
                .WithMany()
                .HasForeignKey(identity => identity.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProductSession>(entity =>
        {
            entity.ToTable("VitreumProductSessions");
            entity.ConfigureByConvention();
            entity.HasKey(session => session.Id);
            entity.Property(session => session.UserId).IsRequired();
            entity.HasIndex(session => session.UserId);
            entity
                .HasOne<VitreumUser>()
                .WithMany()
                .HasForeignKey(session => session.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserCapabilityGrant>(entity =>
        {
            entity.ToTable("VitreumUserCapabilityGrants");
            entity.ConfigureByConvention();
            entity.HasKey(grant => grant.Id);
            entity.Property(grant => grant.UserId).IsRequired();
            entity.Property(grant => grant.Capability).HasConversion<string>().HasMaxLength(64).IsRequired();
            entity.Property(grant => grant.GrantedAt).IsRequired();
            entity.Property(grant => grant.GrantSource).HasMaxLength(128).IsRequired();
            entity.HasIndex(grant => new { grant.UserId, grant.Capability }).IsUnique();
            entity
                .HasOne<VitreumUser>()
                .WithMany()
                .HasForeignKey(grant => grant.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity
                .HasOne<VitreumUser>()
                .WithMany()
                .HasForeignKey(grant => grant.GrantedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<UserCapabilityAudit>(entity =>
        {
            entity.ToTable("VitreumUserCapabilityAudits");
            entity.ConfigureByConvention();
            entity.HasKey(audit => audit.Id);
            entity.Property(audit => audit.UserId).IsRequired();
            entity.Property(audit => audit.Capability).HasConversion<string>().HasMaxLength(64).IsRequired();
            entity.Property(audit => audit.Action).HasMaxLength(32).IsRequired();
            entity.Property(audit => audit.OccurredAt).IsRequired();
            entity.Property(audit => audit.Source).HasMaxLength(128).IsRequired();
            entity.HasIndex(audit => audit.UserId);
            entity.HasIndex(audit => audit.OccurredAt);
            entity.HasIndex(audit => new { audit.UserId, audit.Capability, audit.OccurredAt });
            entity
                .HasOne<VitreumUser>()
                .WithMany()
                .HasForeignKey(audit => audit.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity
                .HasOne<VitreumUser>()
                .WithMany()
                .HasForeignKey(audit => audit.ActorUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
