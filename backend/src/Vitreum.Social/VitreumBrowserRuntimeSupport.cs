using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Vitreum.Social;

internal sealed class VitreumBrowserViewerException : Exception
{
    internal VitreumBrowserViewerException(string code, string message, int status = 409)
        : base(message)
    {
        Code = code;
        Status = status;
    }

    internal VitreumBrowserViewerException(string code, string message, int status, Exception innerException)
        : base(message, innerException)
    {
        Code = code;
        Status = status;
    }

    internal string Code { get; }

    internal int Status { get; }
}

internal interface IVitreumBrowserClock
{
    double MonotonicSeconds { get; }
}

internal sealed class SystemVitreumBrowserClock : IVitreumBrowserClock
{
    public double MonotonicSeconds => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
}

internal interface IVitreumBrowserEventSink
{
    void Write(
        DateTimeOffset timestamp,
        string eventName,
        string correlationId,
        IReadOnlyList<KeyValuePair<string, object?>> fields);
}

internal sealed class ConsoleVitreumBrowserEventSink : IVitreumBrowserEventSink
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = false,
        SkipValidation = false,
    };

    public void Write(
        DateTimeOffset timestamp,
        string eventName,
        string correlationId,
        IReadOnlyList<KeyValuePair<string, object?>> fields)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteString(
                "ts",
                timestamp.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
            writer.WriteString("event", eventName);
            writer.WriteString("correlationId", correlationId);
            foreach (var field in fields)
            {
                writer.WritePropertyName(field.Key);
                WriteValue(writer, field.Value);
            }

            writer.WriteEndObject();
        }

        Console.Out.WriteLine(Encoding.UTF8.GetString(stream.ToArray()));
    }

    private static void WriteValue(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case string text:
                writer.WriteStringValue(text);
                break;
            case bool flag:
                writer.WriteBooleanValue(flag);
                break;
            case int number:
                writer.WriteNumberValue(number);
                break;
            case long number:
                writer.WriteNumberValue(number);
                break;
            case double number:
                writer.WriteNumberValue(number);
                break;
            default:
                writer.WriteStringValue(Convert.ToString(value, CultureInfo.InvariantCulture));
                break;
        }
    }
}

internal interface IVitreumBrowserGraceTimer
{
    bool IsStopped { get; }

    void Cancel();
}

internal interface IVitreumBrowserGraceScheduler
{
    IVitreumBrowserGraceTimer Start(TimeSpan delay, Func<Task> callback);
}

internal sealed class SystemVitreumBrowserGraceScheduler : IVitreumBrowserGraceScheduler
{
    public IVitreumBrowserGraceTimer Start(TimeSpan delay, Func<Task> callback)
    {
        var timer = new SystemVitreumBrowserGraceTimer();
        _ = RunAsync(delay, callback, timer);
        return timer;
    }

    private static async Task RunAsync(
        TimeSpan delay,
        Func<Task> callback,
        SystemVitreumBrowserGraceTimer timer)
    {
        try
        {
            try
            {
                await Task.Delay(delay, timer.CancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (!timer.TryMarkFired())
            {
                return;
            }

            try
            {
                await callback().ConfigureAwait(false);
            }
            catch (Exception)
            {
            }
        }
        finally
        {
            timer.Dispose();
        }
    }

    private sealed class SystemVitreumBrowserGraceTimer : IVitreumBrowserGraceTimer, IDisposable
    {
        private readonly CancellationTokenSource _source = new();
        private int _fired;

        public CancellationToken CancellationToken => _source.Token;

        public bool IsStopped => Volatile.Read(ref _fired) == 1 || _source.IsCancellationRequested;

        public bool TryMarkFired()
        {
            return Interlocked.Exchange(ref _fired, 1) == 0 && !_source.IsCancellationRequested;
        }

        public void Cancel()
        {
            try
            {
                _source.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        public void Dispose()
        {
            _source.Dispose();
        }
    }
}

internal static class VitreumBrowserJson
{
    internal static string? GetString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString() ?? string.Empty;
    }

    internal static bool GetBool(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
    }

    internal static bool IsTruthy(JsonElement? value)
    {
        if (value is null)
        {
            return false;
        }

        var element = value.Value;
        return element.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null or JsonValueKind.Undefined => false,
            JsonValueKind.Number => element.TryGetDouble(out var number) && number != 0 && !double.IsNaN(number),
            JsonValueKind.String => (element.GetString() ?? string.Empty).Length > 0,
            JsonValueKind.Array => element.GetArrayLength() > 0,
            JsonValueKind.Object => true,
            _ => false,
        };
    }
}
