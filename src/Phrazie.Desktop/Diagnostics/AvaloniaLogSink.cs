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

        // Avalonia uses "{Name}" placeholders; fill them positionally.
        var text = messageTemplate;
        Exception? ex = null;
        foreach (var value in propertyValues)
        {
            if (value is Exception e) ex ??= e;
            var start = text.IndexOf('{');
            var end   = start < 0 ? -1 : text.IndexOf('}', start);
            if (end < 0) break;
            text = text[..start] + (value?.ToString() ?? "null") + text[(end + 1)..];
        }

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
}
