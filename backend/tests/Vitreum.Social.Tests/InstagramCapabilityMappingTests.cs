using System.Text.Json;
using Xunit;
namespace Vitreum.Social.Tests;
public sealed class InstagramCapabilityMappingTests
{
    public static IEnumerable<object[]> Writes()
    {
        yield return [new ValidateMedia("https://example.test/a"), "/media/validations", "url"];
        yield return [new BeginUpload("a.jpg","image/jpeg"), "/media/uploads", "filename"];
        yield return [new PrepareMedia("https://example.test/a"), "/media/preparations", "target"];
        yield return [new CreatePost(new("hello", InstagramPostKind.Feed, [])), "/posts", "platforms"];
        yield return [new UpdatePost("p",new("edit",InstagramPostKind.Feed,[])), "/posts/p", "content"];
        yield return [new SendMessage("c","hi"), "/messages", "message"];
        yield return [new React("c","m","❤️"), "/conversations/c/messages/m/reactions", "emoji"];
        yield return [new ThreadControl("c","take"), "/conversations/c/thread-control", "action"];
        yield return [new PrivateReply("c","hello"), "/comments/c/private-replies", "text"];
        yield return [new ModerateComment("c", Hidden:true), "/comments/c", "hidden"];
        yield return [new ReplyMention("m","hello"), "/mentions/m/replies", "text"];
        yield return [new SyncExternalPosts(), "/accounts/a/external-posts/syncs", "postId"];
        yield return [new MetricReport("ad",new(2026,1,1),new(2026,1,2),"instagram"), "/metrics/jobs", "source"];
    }
    [Fact]
    public void CommandsMapToCuratedPathAndBody()
    {
        foreach (var row in Writes())
        {
        var command = (InstagramCommand)row[0]; var path = (string)row[1]; var field = (string)row[2];
        var mapped = ZernioOperatingPort.Map("a","profile",command);
        Assert.Equal(path,mapped.Path);
        var body = JsonSerializer.SerializeToElement(mapped.Body, ZernioV2Client.JsonOptions);
        // Optional null fields are omitted by the transport.
        if (command is not SyncExternalPosts) Assert.True(body.TryGetProperty(field,out _));
        }
    }
    [Fact]
    public void BodylessOperationsAndEscapedIdsStayBodyless()
    {
        foreach (var command in new InstagramCommand[] { new MarkRead("c/x"), new Typing("c/x"), new CompleteUpload("c/x"), new DeletePost("c/x"), new RemoveReaction("c/x","m") })
        {
            var mapped = ZernioOperatingPort.Map("a","p",command);
            Assert.Contains("c%2Fx",mapped.Path); Assert.Null(mapped.Body);
        }
    }

    [Fact]
    public void CommentSubtypesStayDistinct()
    {
        var first = ZernioOperatingPort.Map("a", "p", new Comment("post-1", "first"));
        var reply = ZernioOperatingPort.Map("a", "p", new ReplyComment("comment-1", "reply"));
        var privateReply = ZernioOperatingPort.Map("a", "p", new PrivateReply("comment-1", "private"));
        var moderation = ZernioOperatingPort.Map("a", "p", new ModerateComment("comment-1", Hidden: true));
        var deletion = ZernioOperatingPort.Map("a", "p", new DeleteComment("comment-1"));

        Assert.Equal("createComment", first.Operation);
        Assert.Equal("/comments", first.Path);
        var firstBody = JsonSerializer.SerializeToElement(first.Body, ZernioV2Client.JsonOptions);
        Assert.Equal("post-1", firstBody.GetProperty("postId").GetString());
        Assert.Equal("createCommentReply", reply.Operation);
        Assert.Equal("/comments/comment-1/replies", reply.Path);
        Assert.Equal("createCommentPrivateReply", privateReply.Operation);
        Assert.Equal("/comments/comment-1/private-replies", privateReply.Path);
        Assert.Equal("updateComment", moderation.Operation);
        Assert.Equal("/comments/comment-1", moderation.Path);
        Assert.Equal("deleteComment", deletion.Operation);
        Assert.Equal("/comments/comment-1", deletion.Path);
    }

    [Fact]
    public void PostWindowCommandsUseDedicatedMetricsOperations()
    {
        var create = ZernioOperatingPort.Map(
            "account-1",
            "profile-1",
            new CreatePostWindow("post-1", null, 7, "growth-coach"));
        var delete = ZernioOperatingPort.Map(
            "account-1",
            "profile-1",
            new DeletePostWindow("window-1"));

        Assert.Equal("createPostWindow", create.Operation);
        Assert.Equal("/metrics/post-windows", create.Path);
        using (var body = JsonDocument.Parse(
            JsonSerializer.Serialize(create.Body, ZernioV2Client.JsonOptions)))
        {
            Assert.Equal("post-1", body.RootElement.GetProperty("postId").GetString());
            Assert.Equal("account-1", body.RootElement.GetProperty("accountId").GetString());
            Assert.Equal(7, body.RootElement.GetProperty("trackingDays").GetInt32());
        }

        Assert.Equal("deletePostWindow", delete.Operation);
        Assert.Equal("/metrics/post-windows/window-1", delete.Path);
        Assert.Null(delete.Body);
    }
}
