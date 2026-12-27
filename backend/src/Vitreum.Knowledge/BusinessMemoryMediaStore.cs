namespace Vitreum.Knowledge;

public interface IBusinessMemoryMediaStore
{
    Task<BusinessMemoryMediaContent?> ReadForOwnerAsync(
        Guid tenantId,
        Guid ownerId,
        Guid mediaId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>> ReadBatchForOwnerAsync(
        Guid tenantId,
        Guid ownerId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaContent>> ReadBatchByTenantAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaReference>> ReadReferencesByTenantAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, BusinessMemoryMediaReference>> ReadReferencesForOwnerAsync(
        Guid tenantId,
        Guid ownerId,
        IReadOnlyCollection<Guid> mediaIds,
        CancellationToken cancellationToken = default);
}
