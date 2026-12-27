using System.Globalization;
using System.Text;
using Vitreum.Social;

namespace Vitreum.Admin;

public sealed class InstagramCommentDryRun(
    AdminInstagramOperations operations,
    ConversationCore conversations,
    InstagramDryRunEvidenceStore evidence,
    IAccountBindingReader bindings)
{
    public async Task<InstagramCommentDryRunResult> RunAsync(
        SocialCommentReceivedEto comment,
        CancellationToken cancellationToken = default)
    {
        if (comment.Context.TenantId == Guid.Empty ||
            comment.Context.AccountBindingId == Guid.Empty ||
            string.IsNullOrWhiteSpace(comment.PlatformPostId) ||
            string.IsNullOrWhiteSpace(comment.CommentId) ||
            string.IsNullOrWhiteSpace(comment.ActorId))
        {
            return Skipped("identity_unresolved");
        }

        if (comment.IsOwnAccount)
        {
            return Skipped("own_page");
        }

        if (comment.Historical)
        {
            return Skipped("historical");
        }

        if (!comment.Actionable)
        {
            return Skipped("not_actionable");
        }

        if (!HasTextContent(comment.Text))
        {
            return Skipped("non_textual");
        }

        var binding = await bindings.GetByBindingAsync(
            comment.Context.TenantId,
            comment.Context.AccountBindingId,
            cancellationToken);
        if (binding is null)
        {
            return Skipped("identity_unresolved");
        }

        if (evidence.HasCommentRecord(
                comment.Context.TenantId,
                comment.Context.AccountBindingId,
                comment.PlatformPostId,
                comment.CommentId))
        {
            return Skipped("duplicate");
        }

        var thread = await ReadThreadAsync(
            comment.Context.TenantId,
            comment.PlatformPostId,
            comment.CommentId,
            comment.CreatedAt,
            cancellationToken);
        if (thread.Thread is null)
        {
            return thread.Result ?? Failed(thread.ErrorCode ?? "instagram_comment_read_invalid");
        }

        var matched = thread.Thread;
        if (matched.Current.Comment.IsHidden == true)
        {
            return Skipped("hidden");
        }

        var actorId = matched.Current.Comment.FromValue?.Id;
        if (string.IsNullOrWhiteSpace(actorId) ||
            !string.Equals(actorId, comment.ActorId, StringComparison.Ordinal))
        {
            return Skipped("identity_unresolved");
        }

        if (matched.Current.Comment.FromValue?.IsOwner == true)
        {
            return Skipped("own_page");
        }

        var currentId = matched.Current.Comment.Id;
        if (evidence.HasCommentRecord(
                comment.Context.TenantId,
                comment.Context.AccountBindingId,
                comment.PlatformPostId,
                currentId))
        {
            return Skipped("duplicate");
        }

        var readPost = await ReadSourcePostAsync(
            comment.Context.TenantId,
            comment.Context.AccountBindingId,
            comment.PlatformPostId,
            cancellationToken);
        if (readPost.ErrorCode is not null)
        {
            return Failed(readPost.ErrorCode);
        }

        var parentId = matched.Current.ParentId;
        var parent = parentId is not null &&
                     matched.Nodes.TryGetValue(parentId, out var parentNode) &&
                     parentNode.Comment.IsHidden != true
            ? parentNode
            : null;
        var outcome = await conversations.RunCommentDecisionAsync(
            new ChannelConversationRequest(
                comment.Context.TenantId,
                binding.OwnerUserId,
                comment.Context.AccountBindingId,
                ConversationChannel.PublicComment,
                comment.PlatformPostId,
                actorId,
                currentId,
                ReplyToMessageId: parentId,
                matched.Current.Comment.Message.Trim(),
                Referent: parent?.Comment.Message.Trim(),
                SourcePostText: readPost.Context?.Text,
                matched.History,
                CurrentMedia: [],
                SourceMedia: readPost.Context?.Media ?? [],
                SourcePostObservedAt: null,
                DryRun: true),
            cancellationToken);
        if (outcome.ErrorCode is not null ||
            (!outcome.NoReply && string.IsNullOrWhiteSpace(outcome.Text)))
        {
            return Failed(outcome.ErrorCode ?? "business.invalid_model_response");
        }

        var decision = new InstagramCommentDecision(outcome.NoReply, outcome.Text);
        var key = new InstagramCommentDryRunKey(
            comment.Context.TenantId,
            comment.Context.AccountBindingId,
            comment.PlatformPostId,
            matched.RootId);
        if (!evidence.TryStoreCommentDecision(key, currentId, decision))
        {
            return Skipped("duplicate");
        }

        return outcome.NoReply
            ? new InstagramCommentDryRunResult(
                InstagramDryRunOutcome.NoReply,
                decision,
                null)
            : new InstagramCommentDryRunResult(
                InstagramDryRunOutcome.Draft,
                decision,
                null);
    }

    private async Task<CommentReadResult> ReadThreadAsync(
        Guid tenantId,
        string postId,
        string commentId,
        DateTimeOffset observedAt,
        CancellationToken cancellationToken)
    {
        var nodes = new Dictionary<string, CommentNode>(StringComparer.Ordinal);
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

            nodes.Add(comment.Id, new CommentNode(comment, parentId));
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
        if (firstPage.ErrorCode is not null || firstPage.Comments is null)
        {
            return CommentReadResult.Failed(firstPage.ErrorCode ?? "instagram_comment_read_invalid");
        }

        foreach (var item in firstPage.Comments)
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
            if (replies.ErrorCode is not null || replies.Comments is null)
            {
                return CommentReadResult.Failed(replies.ErrorCode ?? "instagram_comment_read_invalid");
            }

            foreach (var reply in replies.Comments)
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
            return CommentReadResult.Skipped("comment_not_found");
        }

        if (matchedNodes.Length > 1 || conflicts.Contains(matchedNodes[0].Comment.Id))
        {
            return CommentReadResult.Skipped("duplicate");
        }

        var current = matchedNodes[0];
        var rootId = FindRootId(nodes, current.Comment.Id);
        if (rootId is null)
        {
            return CommentReadResult.Skipped("thread_unresolved");
        }

        if (!HasTextContent(current.Comment.Message))
        {
            return CommentReadResult.Skipped("non_textual");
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

        return CommentReadResult.Success(new MatchedComment(
            nodes,
            current,
            rootId,
            history.OrderBy(item => item.OccurredAt).ToArray()));
    }

    private async Task<CommentPageResult> ReadCommentPagesAsync(
        Guid tenantId,
        Comments request,
        CancellationToken cancellationToken)
    {
        var rows = new List<InstagramProviderComment>();
        string? cursor = null;
        var seenCursors = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            InstagramProviderResult result;
            try
            {
                result = await operations.ReadAsync(
                    tenantId,
                    request,
                    new SocialPageRequest(Cursor: cursor),
                    cancellationToken);
            }
            catch (SocialProviderException exception)
            {
                return new CommentPageResult(null, $"instagram_provider_{exception.Code}");
            }

            if (result.Payload is not InstagramProviderListPostCommentsResponse page)
            {
                return new CommentPageResult(null, "instagram_comment_read_invalid");
            }

            rows.AddRange(page.Data ?? []);
            if (!page.Pagination.HasMore)
            {
                return new CommentPageResult(rows, null);
            }

            var next = page.Pagination.NextCursor;
            if (string.IsNullOrWhiteSpace(next) || !seenCursors.Add(next))
            {
                return new CommentPageResult(null, "instagram_comment_pagination_invalid");
            }

            cursor = next;
        }
    }

    private async Task<PostReadResult> ReadSourcePostAsync(
        Guid tenantId,
        Guid accountBindingId,
        string postId,
        CancellationToken cancellationToken)
    {
        InstagramProviderResult result;
        try
        {
            result = await operations.ReadAsync(
                tenantId,
                new Post(postId),
                cancellationToken: cancellationToken);
        }
        catch (SocialProviderException exception) when (
            exception.Code is "resource_not_found" or "instagram_post_not_found")
        {
            return new PostReadResult(null, null);
        }
        catch (SocialProviderException exception)
        {
            return new PostReadResult(null, $"instagram_provider_{exception.Code}");
        }

        if (result.Payload is not InstagramProviderPost post)
        {
            return new PostReadResult(null, "instagram_post_read_invalid");
        }

        var media = new List<ChannelConversationMedia>();
        for (var index = 0; index < post.MediaItems.Count; index++)
        {
            var item = post.MediaItems[index];
            var fixture = evidence.ReadPostMedia(new InstagramCommentPostFixtureMediaKey(
                tenantId,
                accountBindingId,
                postId,
                index));
            var contentType = fixture?.ContentType ?? item.MimeType;
            var bytes = fixture is not null &&
                        contentType is not null &&
                        contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                ? fixture.Bytes
                : null;
            media.Add(new ChannelConversationMedia(
                item.Id ?? index.ToString(CultureInfo.InvariantCulture),
                $"post:{postId}:{index}",
                contentType,
                bytes));
        }

        return new PostReadResult(new PostContext(
            post.ContentNotRetained ? null : post.Content?.Trim(),
            media), null);
    }

    private static string? FindRootId(
        IReadOnlyDictionary<string, CommentNode> nodes,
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

    private static bool HasTextContent(string? value)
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

    private static DateTimeOffset ParseTimestamp(string? value, DateTimeOffset fallback) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : fallback;

    private static InstagramCommentDryRunResult Skipped(string reason) =>
        new(InstagramDryRunOutcome.Skipped, null, reason);

    private static InstagramCommentDryRunResult Failed(string reason) =>
        new(InstagramDryRunOutcome.Failed, null, reason);

    private sealed record CommentNode(
        InstagramProviderComment Comment,
        string? ParentId);

    private sealed record MatchedComment(
        IReadOnlyDictionary<string, CommentNode> Nodes,
        CommentNode Current,
        string RootId,
        IReadOnlyList<ChannelConversationMessage> History);

    private sealed record CommentPageResult(
        IReadOnlyList<InstagramProviderComment>? Comments,
        string? ErrorCode);

    private sealed record CommentReadResult(
        MatchedComment? Thread,
        InstagramCommentDryRunResult? Result,
        string? ErrorCode)
    {
        public static CommentReadResult Success(MatchedComment thread) => new(thread, null, null);
        public static CommentReadResult Skipped(string reason) =>
            new(null, InstagramCommentDryRun.Skipped(reason), null);
        public static CommentReadResult Failed(string errorCode) => new(null, null, errorCode);
    }

    private sealed record PostContext(
        string? Text,
        IReadOnlyList<ChannelConversationMedia> Media);

    private sealed record PostReadResult(PostContext? Context, string? ErrorCode);
}
