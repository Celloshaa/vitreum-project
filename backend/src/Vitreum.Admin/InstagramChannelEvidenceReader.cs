using System.Globalization;
using System.Text;
using Vitreum.Social;

namespace Vitreum.Admin;

internal sealed class InstagramChannelReadException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

internal sealed record InstagramCommentNode(
    InstagramProviderComment Comment,
    string? ParentId);

internal sealed record InstagramCommentThread(
    IReadOnlyDictionary<string, InstagramCommentNode> Nodes,
    InstagramCommentNode Current,
    string RootId,
    IReadOnlyList<ChannelConversationMessage> History);

internal sealed record InstagramCommentThreadRead(
    InstagramCommentThread? Thread,
    string? SkipReason);

internal sealed record InstagramSourcePost(
    string? Content,
    IReadOnlyList<InstagramProviderPostMediaItem> MediaItems);

internal sealed class InstagramChannelEvidenceReader(AdminInstagramOperations operations)
{
    public async Task<IReadOnlyList<InstagramProviderMessageOutput>> ReadMessagesAsync(
        Guid tenantId,
        string conversationId,
        CancellationToken cancellationToken = default)
    {
        var rows = new List<InstagramProviderMessageOutput>();
        string? cursor = null;
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var result = await operations.ReadAsync(
                tenantId,
                new Messages(conversationId, NewestFirst: false, IncludeMetadata: true),
                new SocialPageRequest(Cursor: cursor),
                cancellationToken);
            if (result.Payload is not InstagramProviderListConversationMessagesResponse page)
            {
                throw new InstagramChannelReadException("instagram_dm_read_invalid");
            }

            rows.AddRange(page.Data ?? []);
            if (!page.Pagination.HasMore)
            {
                return rows;
            }

            var next = page.Pagination.NextCursor;
            if (string.IsNullOrWhiteSpace(next) || !seenCursors.Add(next))
            {
                throw new InstagramChannelReadException("instagram_dm_pagination_invalid");
            }

            cursor = next;
        }
    }

    public async Task<InstagramCommentThreadRead> ReadCommentThreadAsync(
        Guid tenantId,
        string postId,
        string commentId,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken = default)
    {
        var nodes = new Dictionary<string, InstagramCommentNode>(StringComparer.Ordinal);
        var conflicts = new HashSet<string>(StringComparer.Ordinal);
        var pendingParents = new Queue<string>();

        void AddTree(InstagramProviderComment comment, string? inheritedParent)
        {
            if (string.IsNullOrWhiteSpace(comment.Id) ||
                string.Equals(comment.Id, inheritedParent, StringComparison.Ordinal))
            {
                return;
            }

            var parentId = string.IsNullOrWhiteSpace(comment.ParentId)
                ? inheritedParent
                : comment.ParentId;
            if (!string.IsNullOrWhiteSpace(parentId) &&
                string.Equals(parentId, comment.Id, StringComparison.Ordinal))
            {
                conflicts.Add(comment.Id);
                return;
            }

            if (nodes.TryGetValue(comment.Id, out var existing))
            {
                if (!string.Equals(existing.ParentId, parentId, StringComparison.Ordinal) ||
                    !string.Equals(existing.Comment.Message, comment.Message, StringComparison.Ordinal) ||
                    !string.Equals(existing.Comment.FromValue?.Id, comment.FromValue?.Id, StringComparison.Ordinal))
                {
                    conflicts.Add(comment.Id);
                }

                return;
            }

            nodes.Add(comment.Id, new InstagramCommentNode(comment, parentId));
            if (comment.RepliesHasMore == true)
            {
                pendingParents.Enqueue(comment.Id);
            }

            foreach (var reply in comment.Replies ?? [])
            {
                AddTree(reply, comment.Id);
            }
        }

        var firstPage = await ReadCommentPagesAsync(
            tenantId,
            new Comments(postId),
            cancellationToken);
        foreach (var item in firstPage)
        {
            AddTree(item, null);
        }

        var expandedParents = new HashSet<string>(StringComparer.Ordinal);
        while (pendingParents.Count > 0)
        {
            var parentId = pendingParents.Dequeue();
            if (!expandedParents.Add(parentId))
            {
                continue;
            }

            var replies = await ReadCommentPagesAsync(
                tenantId,
                new Comments(postId, parentId),
                cancellationToken);
            foreach (var reply in replies)
            {
                AddTree(reply, parentId);
            }
        }

        var exact = nodes.Values
            .Where(node => string.Equals(node.Comment.Id, commentId, StringComparison.Ordinal))
            .ToArray();
        var matchedNodes = exact.Length > 0
            ? exact
            : nodes.Values
                .Where(node => string.Equals(node.Comment.PlatformCommentId, commentId, StringComparison.Ordinal))
                .ToArray();
        if (matchedNodes.Length == 0)
        {
            return new(null, "comment_not_found");
        }

        if (matchedNodes.Length > 1 || conflicts.Contains(matchedNodes[0].Comment.Id))
        {
            return new(null, "comment_duplicate");
        }

        var current = matchedNodes[0];
        var rootId = FindRootId(nodes, current.Comment.Id);
        if (rootId is null)
        {
            return new(null, "thread_unresolved");
        }

        if (current.Comment.IsHidden == true)
        {
            return new(null, "hidden");
        }

        if (!HasTextContent(current.Comment.Message))
        {
            return new(null, "non_textual");
        }

        var currentTime = ParseTimestamp(current.Comment.CreatedTime, observedAt);
        var history = new List<ChannelConversationMessage>();
        foreach (var node in nodes.Values)
        {
            if (string.Equals(node.Comment.Id, current.Comment.Id, StringComparison.Ordinal) ||
                node.Comment.IsHidden == true ||
                FindRootId(nodes, node.Comment.Id) != rootId)
            {
                continue;
            }

            var occurredAt = ParseTimestamp(node.Comment.CreatedTime, observedAt);
            if (occurredAt > currentTime)
            {
                continue;
            }

            history.Add(new ChannelConversationMessage(
                node.Comment.Id,
                node.Comment.FromValue?.IsOwner == true ? "page" : "customer",
                node.Comment.Message?.Trim() ?? string.Empty,
                occurredAt,
                []));
        }

        return new(
            new InstagramCommentThread(
                nodes,
                current,
                rootId,
                history.OrderBy(item => item.OccurredAt).ToArray()),
            null);
    }

    public async Task<InstagramSourcePost?> ReadSourcePostAsync(
        Guid tenantId,
        string postId,
        CancellationToken cancellationToken = default)
    {
        string? cursor = null;
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            InstagramProviderResult result;
            try
            {
                result = await operations.ReadAsync(
                    tenantId,
                    new CommentedPosts(Sort: InstagramCommentedPostSort.Newest),
                    new SocialPageRequest(Cursor: cursor),
                    cancellationToken);
            }
            catch (SocialProviderException exception) when (
                exception.Code is "resource_not_found" or "instagram_post_not_found")
            {
                return null;
            }

            if (result.Payload is not InstagramProviderListCommentedPostsResponse page)
            {
                throw new InstagramChannelReadException("instagram_post_read_invalid");
            }

            if (page.Meta.AccountsFailed > 0)
            {
                throw new InstagramChannelReadException("instagram_post_read_failed");
            }

            var post = page.Data.FirstOrDefault(item =>
                string.Equals(item.Id, postId, StringComparison.Ordinal));
            if (post is not null)
            {
                InstagramProviderPostMediaItem[] media = string.IsNullOrWhiteSpace(post.Picture)
                    ? []
                    : [new InstagramProviderPostMediaItem
                    {
                        Id = $"{post.Id}:picture",
                        Type = "image",
                        Url = post.Picture
                    }];
                return new InstagramSourcePost(post.Content?.Trim(), media);
            }

            if (!page.Pagination.HasMore)
            {
                return null;
            }

            var next = page.Pagination.NextCursor;
            if (string.IsNullOrWhiteSpace(next) || !seenCursors.Add(next))
            {
                throw new InstagramChannelReadException("instagram_post_pagination_invalid");
            }

            cursor = next;
        }
    }

    internal static bool HasTextContent(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        foreach (var rune in value.Normalize(NormalizationForm.FormC).EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (category is UnicodeCategory.UppercaseLetter
                or UnicodeCategory.LowercaseLetter
                or UnicodeCategory.TitlecaseLetter
                or UnicodeCategory.ModifierLetter
                or UnicodeCategory.OtherLetter
                or UnicodeCategory.DecimalDigitNumber
                or UnicodeCategory.LetterNumber
                or UnicodeCategory.OtherNumber)
            {
                return true;
            }
        }

        return false;
    }

    internal static DateTimeOffset ParseTimestamp(string? value, DateTimeOffset fallback) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : fallback;

    private async Task<IReadOnlyList<InstagramProviderComment>> ReadCommentPagesAsync(
        Guid tenantId,
        Comments request,
        CancellationToken cancellationToken)
    {
        var rows = new List<InstagramProviderComment>();
        string? cursor = null;
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var result = await operations.ReadAsync(
                tenantId,
                request,
                new SocialPageRequest(Cursor: cursor),
                cancellationToken);
            if (result.Payload is not InstagramProviderListPostCommentsResponse page)
            {
                throw new InstagramChannelReadException("instagram_comment_read_invalid");
            }

            rows.AddRange(page.Data ?? []);
            if (!page.Pagination.HasMore)
            {
                return rows;
            }

            var next = page.Pagination.NextCursor;
            if (string.IsNullOrWhiteSpace(next) || !seenCursors.Add(next))
            {
                throw new InstagramChannelReadException("instagram_comment_pagination_invalid");
            }

            cursor = next;
        }
    }

    private static string? FindRootId(
        Dictionary<string, InstagramCommentNode> nodes,
        string commentId)
    {
        var current = commentId;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (seen.Add(current))
        {
            if (!nodes.TryGetValue(current, out var node))
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(node.ParentId))
            {
                return node.Comment.Id;
            }

            current = node.ParentId;
        }

        return null;
    }
}
