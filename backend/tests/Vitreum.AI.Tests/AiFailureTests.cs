using System.Text.Json;
using Xunit;

namespace Vitreum.AI.Tests;

public sealed class AiFailureTests
{
    [Theory]
    [InlineData("business.rate_limited")]
    [InlineData("business.configuration_missing")]
    [InlineData("business.embedding_failed")]
    [InlineData("business.transcription_failed")]
    [InlineData("calendar.provider_unavailable")]
    [InlineData("social.provider_billing_required")]
    public void InternalProviderFailureHasOnlyOwnerApprovedPublicMessage(string code)
    {
        Assert.Equal("فعلاً یک مشکلی داریم، لطفاً چند دقیقه بعد مجدداً تلاش کنید",
            AiFailureClassifier.PublicMessageFor(code));
    }

    [Theory]
    [InlineData("business.invalid_media")]
    [InlineData("business.conversation_conflict")]
    [InlineData("calendar.reconnect_required")]
    [InlineData("identity.invalid_credentials")]
    public void ActionableValidationKeepsItsExistingMessageOwnership(string code) =>
        Assert.Null(AiFailureClassifier.PublicMessageFor(code));

    [Fact]
    public void CloudflareNativeCodesSeparateQuotaCapacityAndRateLimit()
    {
        var quota = AiFailureClassifier.ClassifyResponse(
            AiRuntimeOptions.CloudflareProvider,
            429,
            """{"success":false,"errors":[{"code":3036,"message":"quota"}]}""",
            requestId: "cf-request-1");
        Assert.Equal(AiFailureCategory.AllocationExhausted, quota.Category);
        Assert.Equal(3036, quota.NativeCode);
        Assert.Equal("cf-request-1", quota.RequestId);
        Assert.False(quota.AllowsNativeCapacityRetry);

        var ownerQuota = AiFailureClassifier.ClassifyResponse(
            AiRuntimeOptions.CloudflareProvider,
            429,
            """{"success":false,"errors":[{"code":4006,"message":"owner quota"}]}""");
        Assert.Equal(AiFailureCategory.AllocationExhausted, ownerQuota.Category);
        Assert.Equal(4006, ownerQuota.NativeCode);

        var capacity = AiFailureClassifier.ClassifyResponse(
            AiRuntimeOptions.CloudflareProvider,
            503,
            """{"success":false,"errors":[{"code":3040,"message":"capacity"}]}""",
            retryAfter: "17");
        Assert.Equal(AiFailureCategory.CapacityTransient, capacity.Category);
        Assert.Equal(3040, capacity.NativeCode);
        Assert.Equal("17", capacity.RetryAfter);
        Assert.True(capacity.AllowsNativeCapacityRetry);

        var capacityWithoutRetry = AiFailureClassifier.ClassifyResponse(
            AiRuntimeOptions.CloudflareProvider,
            503,
            """{"success":false,"errors":[{"code":3040,"message":"capacity"}]}""");
        Assert.Equal(AiFailureCategory.CapacityTransient, capacityWithoutRetry.Category);
        Assert.False(capacityWithoutRetry.AllowsNativeCapacityRetry);
    }

    [Fact]
    public void OpenRouterRateLimitIsNotTreatedAsCloudflareQuota()
    {
        var rateLimited = AiFailureClassifier.ClassifyResponse(
            AiRuntimeOptions.OpenRouterProvider,
            429,
            """{"error":{"code":4006,"message":"rate limit"}}""",
            requestId: "openrouter-request-1");
        Assert.Equal(AiFailureCategory.RateLimited, rateLimited.Category);
        Assert.Equal(AiRuntimeOptions.OpenRouterProvider, rateLimited.Provider);
        Assert.Equal("openrouter-request-1", rateLimited.RequestId);
        Assert.NotEqual(AiFailureCategory.AllocationExhausted, rateLimited.Category);

        var payment = AiFailureClassifier.ClassifyResponse(
            AiRuntimeOptions.OpenRouterProvider,
            402,
            """{"error":{"code":"insufficient_quota","message":"payment required"}}""");
        Assert.Equal(AiFailureCategory.AllocationExhausted, payment.Category);
        Assert.Equal("insufficient_quota", payment.NativeSubcode);
    }

    [Fact]
    public void InputOverflowAndOutputTruncationRemainDistinct()
    {
        var input = AiFailureClassifier.ClassifyResponse(
            AiRuntimeOptions.OpenRouterProvider,
            400,
            """{"error":{"message":"maximum context length exceeded","code":400}}""");
        Assert.Equal(AiFailureCategory.InputCapacity, input.Category);
        Assert.Equal("compact_or_narrow", input.Recovery);

        var truncated = AiFailureClassifier.Classify(
            new JsonException("incomplete JSON"),
            AiRuntimeOptions.OpenRouterProvider);
        Assert.Equal(AiFailureCategory.OutputIncomplete, truncated.Category);
        Assert.Equal(AiEffectCertainty.NoEffect, truncated.EffectCertainty);
        Assert.Equal("none", truncated.Recovery);

        var localOverflow = AiFailureClassifier.Classify(new AiInputCapacityException("too large"));
        Assert.Equal(AiFailureCategory.InputCapacity, localOverflow.Category);
        Assert.Equal(AiEffectCertainty.NoEffect, localOverflow.EffectCertainty);
    }
}
