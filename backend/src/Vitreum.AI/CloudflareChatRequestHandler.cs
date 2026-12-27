using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitreum.AI;

internal sealed class CloudflareChatRequestHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Post &&
            request.RequestUri?.AbsolutePath.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase) == true &&
            request.Content is not null &&
            string.Equals(request.Content.Headers.ContentType?.MediaType, "application/json", StringComparison.OrdinalIgnoreCase))
        {
            var payload = await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            var patched = DisableThinking(payload);
            if (patched is not null)
            {
                var content = new ByteArrayContent(patched);
                foreach (var header in request.Content.Headers)
                {
                    if (!string.Equals(header.Key, "Content-Length", StringComparison.OrdinalIgnoreCase))
                    {
                        content.Headers.TryAddWithoutValidation(header.Key, header.Value);
                    }
                }

                request.Content = content;
            }
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private static byte[]? DisableThinking(byte[] payload)
    {
        try
        {
            if (JsonNode.Parse(payload) is not JsonObject root ||
                !root.ContainsKey("messages") ||
                root.ContainsKey("chat_template_kwargs"))
            {
                return null;
            }

            root["chat_template_kwargs"] = new JsonObject { ["enable_thinking"] = false };
            return Encoding.UTF8.GetBytes(root.ToJsonString());
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
