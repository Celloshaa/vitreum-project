using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vitreum.Admin;

internal sealed class CalendarHttpException : Exception
{
    public CalendarHttpException(int statusCode, string? nativeReason, string? nativeStatus)
        : base($"Google Calendar returned HTTP {statusCode}.")
    {
        StatusCode = statusCode;
        NativeReason = nativeReason;
        NativeStatus = nativeStatus;
    }

    public int StatusCode { get; }

    public string? NativeReason { get; }

    public string? NativeStatus { get; }

    public bool IsNotAvailable => StatusCode is 404 or 410;

    public bool IsConflict => StatusCode == 412;

    public bool IsRateLimited =>
        StatusCode == 429 ||
        NativeReason is "rateLimitExceeded" or "userRateLimitExceeded";

    public bool IsAuthorization =>
        StatusCode is 401 or 403 && !IsRateLimited;

    public bool IsTransient => StatusCode == 429 || StatusCode >= 500;
}

public sealed record GoogleEventDateTime(
    string? Date,
    string? DateTime,
    string? TimeZone);

public sealed record GoogleEventReminder(
    string Method,
    int Minutes);

public sealed record GoogleEventReminders(
    bool? UseDefault,
    IReadOnlyList<GoogleEventReminder> Overrides);

public sealed record GoogleCalendarEvent(
    string Id,
    string? ETag,
    string? Status,
    string? Summary,
    string? Description,
    GoogleEventDateTime? Start,
    GoogleEventDateTime? End,
    GoogleEventReminders? Reminders,
    JsonObject Raw);

public interface IGoogleCalendarClient
{
    Task<string> InsertCalendarAsync(
        string accessToken,
        string summary,
        CancellationToken cancellationToken = default);

    Task PatchCalendarListAsync(
        string accessToken,
        string calendarId,
        CancellationToken cancellationToken = default);

    Task<GoogleCalendarEvent> InsertEventAsync(
        string accessToken,
        string calendarId,
        JsonObject body,
        CancellationToken cancellationToken = default);

    Task<GoogleCalendarEvent?> GetEventAsync(
        string accessToken,
        string calendarId,
        string eventId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GoogleCalendarEvent>> ListEventsAsync(
        string accessToken,
        string calendarId,
        string? timeMin,
        string? timeMax,
        int? maxResults = null,
        CancellationToken cancellationToken = default);

    Task<GoogleCalendarEvent> UpdateEventAsync(
        string accessToken,
        string calendarId,
        string eventId,
        string expectedETag,
        JsonObject body,
        CancellationToken cancellationToken = default);

    Task DeleteEventAsync(
        string accessToken,
        string calendarId,
        string eventId,
        string expectedETag,
        CancellationToken cancellationToken = default);
}

internal sealed class GoogleCalendarClient : IGoogleCalendarClient
{
    private const string BaseUrl = "https://www.googleapis.com/calendar/v3";

    private readonly HttpClient _httpClient;

    public GoogleCalendarClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<string> InsertCalendarAsync(
        string accessToken,
        string summary,
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject { ["summary"] = summary };
        var response = await SendAsync(
            HttpMethod.Post,
            "/calendars",
            accessToken,
            body,
            ifMatch: null,
            allowNotFound: false,
            cancellationToken);
        var id = response?["id"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new CalendarHttpException(502, "calendar_create_missing_id", null);
        }

        return id;
    }

    public async Task PatchCalendarListAsync(
        string accessToken,
        string calendarId,
        CancellationToken cancellationToken = default)
    {
        var body = new JsonObject
        {
            ["selected"] = true,
            ["hidden"] = false,
            ["defaultReminders"] = new JsonArray
            {
                new JsonObject
                {
                    ["method"] = "popup",
                    ["minutes"] = 0
                }
            }
        };
        await SendAsync(
            HttpMethod.Patch,
            $"/users/me/calendarList/{Segment(calendarId)}",
            accessToken,
            body,
            ifMatch: null,
            allowNotFound: false,
            cancellationToken);
    }

    public async Task<GoogleCalendarEvent> InsertEventAsync(
        string accessToken,
        string calendarId,
        JsonObject body,
        CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(
            HttpMethod.Post,
            $"/calendars/{Segment(calendarId)}/events",
            accessToken,
            body,
            ifMatch: null,
            allowNotFound: false,
            cancellationToken);
        return ParseEvent(response);
    }

    public async Task<GoogleCalendarEvent?> GetEventAsync(
        string accessToken,
        string calendarId,
        string eventId,
        CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(
            HttpMethod.Get,
            $"/calendars/{Segment(calendarId)}/events/{Segment(eventId)}",
            accessToken,
            body: null,
            ifMatch: null,
            allowNotFound: true,
            cancellationToken);
        return response is null ? null : ParseEvent(response);
    }

    public async Task<IReadOnlyList<GoogleCalendarEvent>> ListEventsAsync(
        string accessToken,
        string calendarId,
        string? timeMin,
        string? timeMax,
        int? maxResults = null,
        CancellationToken cancellationToken = default)
    {
        var events = new List<GoogleCalendarEvent>();
        string? pageToken = null;
        while (true)
        {
            var query = new Dictionary<string, string>
            {
                ["singleEvents"] = "true",
                ["orderBy"] = "startTime",
                ["showDeleted"] = "false"
            };
            if (maxResults is int limit)
            {
                query["maxResults"] = limit.ToString(CultureInfo.InvariantCulture);
            }

            if (!string.IsNullOrWhiteSpace(timeMin))
            {
                query["timeMin"] = timeMin;
            }

            if (!string.IsNullOrWhiteSpace(timeMax))
            {
                query["timeMax"] = timeMax;
            }

            if (!string.IsNullOrWhiteSpace(pageToken))
            {
                query["pageToken"] = pageToken;
            }

            var response = await SendAsync(
                HttpMethod.Get,
                $"/calendars/{Segment(calendarId)}/events{Query(query)}",
                accessToken,
                body: null,
                ifMatch: null,
                allowNotFound: false,
                cancellationToken);
            if (response?["items"] is JsonArray items)
            {
                foreach (var item in items)
                {
                    if (item is JsonObject itemObject)
                    {
                        events.Add(ParseEvent(itemObject));
                    }
                }
            }

            if (maxResults is not null)
            {
                break;
            }

            pageToken = response?["nextPageToken"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(pageToken))
            {
                break;
            }
        }

        return events;
    }

    public async Task<GoogleCalendarEvent> UpdateEventAsync(
        string accessToken,
        string calendarId,
        string eventId,
        string expectedETag,
        JsonObject body,
        CancellationToken cancellationToken = default)
    {
        var response = await SendAsync(
            HttpMethod.Put,
            $"/calendars/{Segment(calendarId)}/events/{Segment(eventId)}",
            accessToken,
            body,
            expectedETag,
            allowNotFound: false,
            cancellationToken);
        return ParseEvent(response);
    }

    public async Task DeleteEventAsync(
        string accessToken,
        string calendarId,
        string eventId,
        string expectedETag,
        CancellationToken cancellationToken = default)
    {
        await SendAsync(
            HttpMethod.Delete,
            $"/calendars/{Segment(calendarId)}/events/{Segment(eventId)}",
            accessToken,
            body: null,
            expectedETag,
            allowNotFound: false,
            cancellationToken);
    }

    private async Task<JsonNode?> SendAsync(
        HttpMethod method,
        string relativeUrl,
        string accessToken,
        JsonNode? body,
        string? ifMatch,
        bool allowNotFound,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, new Uri(BaseUrl + relativeUrl));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (!string.IsNullOrWhiteSpace(ifMatch))
        {
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        if (body is not null)
        {
            request.Content = new StringContent(
                body.ToJsonString(),
                Encoding.UTF8,
                "application/json");
        }

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (allowNotFound && response.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Gone)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            throw await BuildExceptionAsync(response, cancellationToken);
        }

        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        if (stream.CanSeek && stream.Length == 0)
        {
            return null;
        }

        try
        {
            return await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            throw new CalendarHttpException(502, "invalid_provider_payload", null);
        }
    }

    private static async Task<CalendarHttpException> BuildExceptionAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        string? nativeReason = null;
        string? nativeStatus = null;
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (document.RootElement.TryGetProperty("error", out var error) &&
                error.ValueKind == JsonValueKind.Object)
            {
                if (error.TryGetProperty("status", out var status) &&
                    status.ValueKind == JsonValueKind.String)
                {
                    nativeStatus = status.GetString();
                }

                if (error.TryGetProperty("errors", out var errors) &&
                    errors.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in errors.EnumerateArray())
                    {
                        if (item.TryGetProperty("reason", out var reason) &&
                            reason.ValueKind == JsonValueKind.String)
                        {
                            nativeReason = reason.GetString();
                            break;
                        }
                    }
                }
            }
        }
        catch (JsonException)
        {
        }
        catch (NotSupportedException)
        {
        }

        return new CalendarHttpException((int)response.StatusCode, nativeReason, nativeStatus);
    }

    private static GoogleCalendarEvent ParseEvent(JsonNode? node)
    {
        if (node is not JsonObject raw)
        {
            throw new CalendarHttpException(502, "invalid_provider_payload", null);
        }

        var id = raw["id"]?.GetValue<string>();
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new CalendarHttpException(502, "invalid_provider_payload", null);
        }

        GoogleEventReminders? reminders = null;
        if (raw["reminders"] is JsonObject reminderObject)
        {
            var overrides = new List<GoogleEventReminder>();
            if (reminderObject["overrides"] is JsonArray overrideArray)
            {
                foreach (var item in overrideArray)
                {
                    if (item is JsonObject entry &&
                        entry["method"]?.GetValue<string>() is string method &&
                        entry["minutes"] is JsonValue minutesValue &&
                        minutesValue.TryGetValue<int>(out var minutes))
                    {
                        overrides.Add(new GoogleEventReminder(method, minutes));
                    }
                }
            }

            bool? useDefault = null;
            if (reminderObject["useDefault"] is JsonValue useDefaultValue &&
                useDefaultValue.TryGetValue<bool>(out var parsedUseDefault))
            {
                useDefault = parsedUseDefault;
            }

            reminders = new GoogleEventReminders(useDefault, overrides);
        }

        return new GoogleCalendarEvent(
            id,
            raw["etag"]?.GetValue<string>(),
            raw["status"]?.GetValue<string>(),
            raw["summary"]?.GetValue<string>(),
            raw["description"]?.GetValue<string>(),
            ParseDateTime(raw["start"]),
            ParseDateTime(raw["end"]),
            reminders,
            raw);
    }

    private static GoogleEventDateTime? ParseDateTime(JsonNode? node)
    {
        if (node is not JsonObject value)
        {
            return null;
        }

        return new GoogleEventDateTime(
            value["date"]?.GetValue<string>(),
            value["dateTime"]?.GetValue<string>(),
            value["timeZone"]?.GetValue<string>());
    }

    private static string Segment(string value) => Uri.EscapeDataString(value);

    private static string Query(IReadOnlyDictionary<string, string> values) =>
        "?" + string.Join('&', values.Select(pair =>
            $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
}
