using Volo.Abp.Domain.Entities;

namespace Vitreum.Identity;

public enum VitreumCapability
{
    PlatformOwner = 1
}

public sealed class UserCapabilityGrant : Entity<Guid>
{
    public override Guid Id { get; protected set; }
    public Guid UserId { get; private set; }
    public VitreumCapability Capability { get; private set; }
    public DateTimeOffset GrantedAt { get; private set; }
    public Guid? GrantedByUserId { get; private set; }
    public string GrantSource { get; private set; } = string.Empty;

    private UserCapabilityGrant()
    {
    }

    internal UserCapabilityGrant(
        Guid id,
        Guid userId,
        VitreumCapability capability,
        DateTimeOffset grantedAt,
        Guid? grantedByUserId,
        string grantSource)
    {
        Id = id;
        UserId = userId;
        Capability = capability;
        GrantedAt = grantedAt;
        GrantedByUserId = grantedByUserId;
        GrantSource = grantSource;
    }
}

public sealed class UserCapabilityAudit : Entity<Guid>
{
    public override Guid Id { get; protected set; }
    public Guid UserId { get; private set; }
    public VitreumCapability Capability { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
    public Guid? ActorUserId { get; private set; }
    public string Source { get; private set; } = string.Empty;

    private UserCapabilityAudit()
    {
    }

    internal UserCapabilityAudit(
        Guid id,
        Guid userId,
        VitreumCapability capability,
        string action,
        DateTimeOffset occurredAt,
        Guid? actorUserId,
        string source)
    {
        Id = id;
        UserId = userId;
        Capability = capability;
        Action = action;
        OccurredAt = occurredAt;
        ActorUserId = actorUserId;
        Source = source;
    }
}

public sealed record VitreumCurrentUser(
    bool Authenticated,
    Guid? UserId,
    Guid? TenantId,
    string? DisplayName,
    string? Email,
    bool PlatformOwner);
