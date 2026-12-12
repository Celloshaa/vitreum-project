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
    }
}
