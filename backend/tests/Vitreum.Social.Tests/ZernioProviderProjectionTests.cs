using System.Text.Json;
using Xunit;

namespace Vitreum.Social.Tests;

public sealed class ZernioProviderProjectionTests
{
    [Fact]
    public void PostWindowProjectionPreservesNestedFieldsUnknownFieldsAndOpenEnums()
    {
        using var document = JsonDocument.Parse(
            """
            {
              "id":"window-1",
              "postId":"post-1",
              "accountId":"account-1",
              "platform":"instagram",
              "platformPostId":"ig-post-1",
              "startsAt":"2026-12-11T00:00:00Z",
              "endsAt":"2026-12-18T00:00:00Z",
              "status":"future_provider_status",
              "finalReadAt":null,
              "completionReason":null,
              "requestedBy":"api",
              "latest":{
                "views":10,
                "likes":2,
                "comments":1,
                "shares":3,
                "saves":4,
                "syncedAt":"2026-12-11T01:00:00Z",
                "futureNestedMetric":{"value":99}
              },
              "futureTopLevel":{"array":[1,2,3]}
            }
            """);

        var payload = Assert.IsType<InstagramProviderPostWindow>(
            InstagramProviderResponseRegistry.DeserializeResponse(
                "getPostWindow",
                document.RootElement));

        Assert.Equal("window-1", payload.Id);
        Assert.Equal("future_provider_status", payload.Status.Value);
        Assert.NotNull(payload.Latest);
        Assert.Equal(10m, payload.Latest.Views);
        Assert.True(payload.ExtensionData!.ContainsKey("futureTopLevel"));
        Assert.True(payload.Latest.ExtensionData!.ContainsKey("futureNestedMetric"));
        Assert.Equal(3, payload.ExtensionData["futureTopLevel"]
            .GetProperty("array")
            .GetArrayLength());
    }

    [Fact]
    public void UnionKeepsKnownVariantTypedAndRawOnlyForUnknownFutureShape()
    {
        const string knownJson =
            """
            {
              "id":"window-1",
              "postId":"post-1",
              "accountId":"account-1",
              "platform":"instagram",
              "platformPostId":"ig-post-1",
              "startsAt":"2026-12-11T00:00:00Z",
              "endsAt":"2026-12-18T00:00:00Z",
              "status":"active",
              "finalReadAt":null,
              "completionReason":null,
              "requestedBy":"api",
              "latest":null
            }
            """;

        var known = JsonSerializer.Deserialize<InstagramProviderCreatePostWindowResponseUnion>(
            knownJson,
            ZernioV2Client.JsonOptions)!;

        Assert.NotNull(known.Option1);
        Assert.Null(known.Option2);
        Assert.Null(known.Unknown);
        var serialized = JsonSerializer.SerializeToElement(known, ZernioV2Client.JsonOptions);
        Assert.Equal("window-1", serialized.GetProperty("id").GetString());

        const string unknownJson = """{"futureKind":"new_window_result","futurePayload":{"x":1}}""";
        var unknown = JsonSerializer.Deserialize<InstagramProviderCreatePostWindowResponseUnion>(
            unknownJson,
            ZernioV2Client.JsonOptions)!;

        Assert.Null(unknown.Option1);
        Assert.Null(unknown.Option2);
        Assert.True(unknown.Unknown.HasValue);
        Assert.Equal(
            "new_window_result",
            unknown.Unknown.Value.GetProperty("futureKind").GetString());
    }

    [Fact]
    public void ListPostWindowsProjectionPreservesTypedNestedArrayAndPagination()
    {
        using var document = JsonDocument.Parse(
            """
            {
              "data":[
                {
                  "id":"window-1",
                  "postId":"post-1",
                  "accountId":"account-1",
                  "platform":"instagram",
                  "platformPostId":"ig-post-1",
                  "startsAt":"2026-12-11T00:00:00Z",
                  "endsAt":"2026-12-18T00:00:00Z",
                  "status":"active",
                  "finalReadAt":null,
                  "completionReason":null,
                  "requestedBy":"api",
                  "latest":null
                }
              ],
              "pagination":{"nextCursor":"next-1","hasMore":true},
              "futurePageMeta":{"source":"provider"}
            }
            """);

        var payload = Assert.IsType<InstagramProviderListPostWindowsResponse>(
            InstagramProviderResponseRegistry.DeserializeResponse(
                "listPostWindows",
                document.RootElement));

        var item = Assert.Single(payload.Data);
        Assert.Equal("window-1", item.Id);
        Assert.Equal("next-1", payload.Pagination.NextCursor);
        Assert.True(payload.Pagination.HasMore);
        Assert.True(payload.ExtensionData!.ContainsKey("futurePageMeta"));
    }
}
