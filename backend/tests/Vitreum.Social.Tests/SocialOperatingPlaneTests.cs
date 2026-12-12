using Microsoft.Extensions.Configuration;
using System.Net.Http;
using Vitreum.Social;
using Xunit;
namespace Vitreum.Social.Tests;
public sealed class SocialOperatingPlaneTests
{
    [Fact]
    public void TenantBudgetsAreIndependentAndDefaultToSixty()
    {
        var budget = new SocialRequestBudget(new());
        var first = Guid.NewGuid(); var second = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < 60; i++) budget.Acquire(first, 1, now);
        Assert.Throws<SocialProviderException>(() => budget.Acquire(first, 1, now));
        budget.Acquire(second, 1, now);
        budget.Acquire(first, 1, now.AddMinutes(1));
    }
    [Fact]
    public void OverridesAndGlobalRetryAfterAreHonored()
    {
        var budget = new SocialRequestBudget(new(2)); var now = DateTimeOffset.UtcNow;
        var tenant = Guid.NewGuid(); budget.Acquire(tenant, 2, now);
        Assert.Throws<SocialProviderException>(() => budget.Acquire(tenant, 1, now));
        using var response = new HttpResponseMessage();
        response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
        budget.Observe(response.Headers, now);
        Assert.Throws<SocialProviderException>(() => budget.Acquire(Guid.NewGuid(), 1, now));
    }
    [Fact]
    public void CursorsStayOpaqueAndBounded()
    {
        var request = new SocialPageRequest("opaque+/=cursor", 100); request.Validate();
        Assert.Equal("opaque+/=cursor", request.Cursor);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SocialPageRequest(Size: 101).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new SocialPageRequest(new string('x',4097)).Validate());
    }
    [Fact]
    public void CommandKeysAreStableAndTenantSpecific()
    {
        var tenant = Guid.NewGuid();
        Assert.Equal(SocialOutboundCommand.Key(tenant,"publish:1"), SocialOutboundCommand.Key(tenant,"publish:1"));
        Assert.NotEqual(SocialOutboundCommand.Key(tenant,"publish:1"), SocialOutboundCommand.Key(Guid.NewGuid(),"publish:1"));
    }
    [Fact]
    public void EventAllowlistHasExactlyThirtyEntries() => Assert.Equal(30, ZernioWebhookIngress.SupportedEvents.Count);

    [Fact]
    public void ConfigurationParsesDefaultAndTenantOverrides()
    {
        var tenant = Guid.NewGuid();
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        {
            ["Social:RequestsPerMinute"] = "90", ["Social:TenantRequestsPerMinute:" + tenant] = "3"
        }).Build();
        var options = SocialBudgetOptions.Read(config);
        Assert.Equal(90, options.RequestsPerMinute); Assert.Equal(3, options.TenantOverrides![tenant]);
    }
    [Theory]
    [InlineData("RateLimit")]
    [InlineData("X-RateLimit")]
    public void StandardAndLegacyHeadersBlockOperators(string prefix)
    {
        var budget = new SocialRequestBudget(new()); var now = DateTimeOffset.UtcNow;
        using var response = new HttpResponseMessage();
        response.Headers.TryAddWithoutValidation(prefix + "-Remaining", "0");
        response.Headers.TryAddWithoutValidation(prefix + "-Reset", "30");
        budget.Observe(response.Headers,now);
        Assert.Throws<SocialProviderException>(() => budget.Acquire(null,1,now));
        budget.Acquire(null,1,now.AddSeconds(31));
    }

    [Theory]
    [InlineData("{\"historical\":true}")]
    [InlineData("{\"origin\":\"history\"}")]
    public void HistoricalMarkersAreNeverActionable(string payload)
    {
        var item = new SocialInboundEvent(Guid.NewGuid(),Guid.NewGuid(),"zernio","event","social.account.connected","account",null,null,null,null,DateTimeOffset.UtcNow,DateTimeOffset.UtcNow,"sha",payload);
        new ZernioEventNormalizer().Normalize(item);
        Assert.True(item.Historical); Assert.False(item.Actionable);
    }
    [Fact]
    public void InvalidMessageShapeFailsNormalization()
    {
        var item = new SocialInboundEvent(Guid.NewGuid(),Guid.NewGuid(),"zernio","event","social.message.received","account",null,null,null,null,DateTimeOffset.UtcNow,DateTimeOffset.UtcNow,"sha","{\"message\":{}}");
        Assert.Throws<System.Text.Json.JsonException>(() => new ZernioEventNormalizer().Normalize(item));
    }
    [Fact]
    public void SuccessfulNormalizationClearsPriorRetryMetadata()
    {
        var item = new SocialInboundEvent(Guid.NewGuid(),Guid.NewGuid(),"zernio","event","social.account.connected","account",null,null,null,null,DateTimeOffset.UtcNow,DateTimeOffset.UtcNow,"sha","{}");
        item.ProcessingErrorCode = "normalization_failed"; item.NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(1);
        item.Normalize(null,null,null,null,false,false);
        Assert.Equal("processed",item.ProcessingState); Assert.Null(item.ProcessingErrorCode); Assert.Null(item.NextAttemptAt);
    }
    [Fact]
    public void ApplicationServicesDependOnlyOnNeutralProviderContracts()
    {
        foreach (var type in new[] { typeof(InstagramConnectionService), typeof(InstagramOperatingPlane), typeof(SocialCommandExecutor) })
            foreach (var constructor in type.GetConstructors())
                Assert.DoesNotContain(constructor.GetParameters(), p => p.ParameterType.Name.Contains("Zernio", StringComparison.Ordinal));
    }
}
