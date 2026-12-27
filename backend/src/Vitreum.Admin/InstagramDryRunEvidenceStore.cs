using System.Collections.Concurrent;

namespace Vitreum.Admin;

public enum InstagramDryRunOutcome
{
    Draft,
    NoReply,
    Skipped,
    Failed
}

public sealed record InstagramDmDryRunKey(
    Guid TenantId,
    Guid AccountBindingId,
    string Provider,
    string ConversationId,
    string CustomerId);

public sealed record InstagramCommentDryRunKey(
    Guid TenantId,
    Guid AccountBindingId,
    string PostId,
    string RootThreadId);

public sealed record InstagramDmDryRunResult(
    InstagramDryRunOutcome Outcome,
    string? Draft,
    string? ReasonCode);

public sealed record InstagramCommentDryRunResult(
    InstagramDryRunOutcome Outcome,
    InstagramCommentDecision? Decision,
    string? ReasonCode);

public sealed record InstagramCommentDecision(bool NoReply, string? Reply);

public sealed record InstagramDmFixtureMediaKey(
    Guid TenantId,
    Guid AccountBindingId,
    string Provider,
    string ConversationId,
    string MessageId,
    int Ordinal);

public sealed record InstagramCommentPostFixtureMediaKey(
    Guid TenantId,
    Guid AccountBindingId,
    string PostId,
    int Ordinal);

public sealed record InstagramDryRunMedia(byte[] Bytes, string ContentType);

public sealed record InstagramDmDryRunRecord(
    InstagramDmDryRunKey Key,
    string MessageId,
    string Draft,
    DateTimeOffset RecordedAt);

public sealed record InstagramCommentDryRunRecord(
    InstagramCommentDryRunKey Key,
    string CommentId,
    InstagramCommentDecision Decision,
    DateTimeOffset RecordedAt);

public sealed class InstagramDryRunEvidenceStore
{
    private readonly ConcurrentDictionary<InstagramDmFixtureMediaKey, InstagramDryRunMedia> _dmMedia = new();
    private readonly ConcurrentDictionary<InstagramCommentPostFixtureMediaKey, InstagramDryRunMedia> _postMedia = new();
    private readonly ConcurrentDictionary<(InstagramDmDryRunKey Key, string MessageId), InstagramDmDryRunRecord> _dmDrafts = new();
    private readonly ConcurrentDictionary<(Guid TenantId, Guid AccountBindingId, string PostId, string CommentId), InstagramCommentDryRunRecord> _commentDecisions = new();

    public void SeedDmMedia(
        InstagramDmFixtureMediaKey key,
        string contentType,
        ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty || string.IsNullOrWhiteSpace(contentType))
        {
            throw new ArgumentException("Fixture media requires bytes and a content type.");
        }

        _dmMedia[key] = new InstagramDryRunMedia(bytes.ToArray(), contentType.Trim());
    }

    public void SeedPostMedia(
        InstagramCommentPostFixtureMediaKey key,
        string contentType,
        ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty || string.IsNullOrWhiteSpace(contentType))
        {
            throw new ArgumentException("Fixture media requires bytes and a content type.");
        }

        _postMedia[key] = new InstagramDryRunMedia(bytes.ToArray(), contentType.Trim());
    }

    public InstagramDryRunMedia? ReadDmMedia(InstagramDmFixtureMediaKey key) =>
        _dmMedia.TryGetValue(key, out var media)
            ? new InstagramDryRunMedia(media.Bytes.ToArray(), media.ContentType)
            : null;

    public InstagramDryRunMedia? ReadPostMedia(InstagramCommentPostFixtureMediaKey key) =>
        _postMedia.TryGetValue(key, out var media)
            ? new InstagramDryRunMedia(media.Bytes.ToArray(), media.ContentType)
            : null;

    public bool HasDmRecord(InstagramDmDryRunKey key, string messageId) =>
        _dmDrafts.ContainsKey((key, messageId));

    public bool TryStoreDmDraft(InstagramDmDryRunKey key, string messageId, string draft) =>
        _dmDrafts.TryAdd(
            (key, messageId),
            new InstagramDmDryRunRecord(key, messageId, draft, DateTimeOffset.UtcNow));

    public bool HasCommentRecord(
        Guid tenantId,
        Guid accountBindingId,
        string postId,
        string commentId) =>
        _commentDecisions.ContainsKey((tenantId, accountBindingId, postId, commentId));

    public bool TryStoreCommentDecision(
        InstagramCommentDryRunKey key,
        string commentId,
        InstagramCommentDecision decision) =>
        _commentDecisions.TryAdd(
            (key.TenantId, key.AccountBindingId, key.PostId, commentId),
            new InstagramCommentDryRunRecord(
                key,
                commentId,
                new InstagramCommentDecision(decision.NoReply, decision.Reply),
                DateTimeOffset.UtcNow));

    public IReadOnlyList<InstagramDmDryRunRecord> DmDrafts =>
        _dmDrafts.Values.OrderBy(record => record.RecordedAt).ToArray();

    public IReadOnlyList<InstagramCommentDryRunRecord> CommentDecisions =>
        _commentDecisions.Values.OrderBy(record => record.RecordedAt).ToArray();
}
