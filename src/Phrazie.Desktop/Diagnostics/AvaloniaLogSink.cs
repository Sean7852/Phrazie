using Avalonia.Logging;

namespace Phrazie.Desktop.Diagnostics;

/// <summary>
/// Sends Avalonia's own warnings and errors (binding failures, layout problems,
/// exceptions Avalonia catches internally) into the Phrazie log.
/// </summary>
public sealed class AvaloniaLogSink : ILogSink
{
    private readonly LogEventLevel _minimum;

    public AvaloniaLogSink(LogEventLevel minimum = LogEventLevel.Warning) => _minimum = minimum;

    public bool IsEnabled(LogEventLevel level, string area) => level >= _minimum;

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate)
        => Log(level, area, source, messageTemplate, Array.Empty<object?>());

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate,
                    params object?[] propertyValues)
    {
        if (!IsEnabled(level, area)) return;

        var (text, ex) = Format(messageTemplate, propertyValues);

        var mapped = level switch
        {
            LogEventLevel.Fatal   => LogLevel.Fatal,
            LogEventLevel.Error   => LogLevel.Error,
            LogEventLevel.Warning => LogLevel.Warn,
            LogEventLevel.Information => LogLevel.Info,
            _                     => LogLevel.Debug,
        };

        var src = source is null ? string.Empty : $" ({source.GetType().Name})";
        Diagnostics.Log.Write(mapped, $"Avalonia.{area}", text + src, ex);
    }

    /// <summary>
    /// Fills Avalonia's "{Name}" placeholders positionally and returns the first
    /// Exception among the values (if any).
    /// </summary>
    internal static (string Text, Exception? Exception) Format(string messageTemplate, object?[] propertyValues)
    {
        var text = messageTemplate;
        Exception? ex = null;
        var searchFrom = 0;
        foreach (var value in propertyValues)
        {
            if (value is Exception e) ex ??= e;
            var start = text.IndexOf('{', searchFrom);
            var end   = start < 0 ? -1 : text.IndexOf('}', start);
            if (end < 0) break;
            var replacement = value?.ToString() ?? "null";
            text       = text[..start] + replacement + text[(end + 1)..];
            searchFrom = start + replacement.Length; // don't re-scan braces that came from a value
        }
        return (text, ex);
    }
}
