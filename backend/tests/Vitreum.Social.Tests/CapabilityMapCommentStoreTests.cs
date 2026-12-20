using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.Testing;
using Xunit;

namespace Vitreum.Social.Tests;

[Collection("Social integration")]
public sealed class CapabilityMapCommentStoreTests : AbpIntegratedTest<SocialTestModule>
{
    protected override void SetAbpApplicationCreationOptions(AbpApplicationCreationOptions options)
    {
        options.UseAutofac();
    }

    [Fact]
    public async Task CommentsPersistExactChronologicallyAndStayTenantScoped()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var store = GetRequiredService<CapabilityMapCommentStore>();
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var authorId = Guid.NewGuid();
        var itemId = $"op-{Guid.NewGuid():N}";
        var firstBody = "  first line\nsecond line <tag> & exact text  ";
        var secondBody = "later correction: keep both comments";

        var first = await store.AddAsync(tenantId, "operation", itemId, firstBody, authorId, "مالک آزمون", cancellationToken);
        var second = await store.AddAsync(tenantId, "operation", itemId, secondBody, authorId, "مالک آزمون", cancellationToken);
        await store.AddAsync(otherTenantId, "operation", itemId, "other tenant comment", authorId, "مالک آزمون", cancellationToken);

        var comments = await store.ListAsync(tenantId, "operation", itemId, cancellationToken);
        var allTenantComments = await store.ListAsync(tenantId, null, null, cancellationToken);
        var otherTenantComments = await store.ListAsync(otherTenantId, "operation", itemId, cancellationToken);

        Assert.Equal(2, comments.Count);
        Assert.Equal(new[] { first.Id, second.Id }, comments.Select(comment => comment.Id).ToArray());
        Assert.Equal(firstBody, comments[0].Body);
        Assert.Equal(secondBody, comments[1].Body);
        Assert.Equal("مالک آزمون", comments[0].AuthorLabel);
        Assert.True(comments[0].CreatedAtUtc <= comments[1].CreatedAtUtc);
        Assert.Equal(new[] { first.Id, second.Id }, allTenantComments.Select(comment => comment.Id).ToArray());
        Assert.Equal("other tenant comment", Assert.Single(otherTenantComments).Body);
    }
}
