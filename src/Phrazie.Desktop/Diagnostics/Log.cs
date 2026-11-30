using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Phrazie.Desktop.Diagnostics;

public enum LogLevel { Debug, Info, Warn, Error, Fatal }

/// <summary>
/// Minimal, dependency-free file logger. Calls never block on disk: lines are queued and
/// written by a background thread, which flushes after every batch so little is lost if the
/// process dies. One file per run under &lt;LocalAppData&gt;/Phrazie/logs, last <see cref="KeepRuns"/> kept.
/// </summary>
public static class Log
{
    public const int KeepRuns = 10;

    public static string LogDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Phrazie", "logs");

    /// <summary>Path of this run's log file (null until <see cref="Initialize"/> runs).</summary>
    public static string? CurrentFile { get; private set; }

    private static readonly BlockingCollection<string> _queue = new(new ConcurrentQueue<string>(), 10_000);
    private static Thread?       _writer;
    private static StreamWriter? _stream;

    public static void Initialize()
    {
        if (_writer is not null) return;

        try
        {
            Directory.CreateDirectory(LogDirectory);
            Prune("phrazie-*.log", KeepRuns - 1);

            CurrentFile = Path.Combine(LogDirectory, $"phrazie-{DateTime.Now:yyyyMMdd-HHmmss}.log");
            _stream = new StreamWriter(new FileStream(CurrentFile, FileMode.Create, FileAccess.Write, FileShare.ReadWrite),
                                       new UTF8Encoding(false));
        }
        catch
        {
            _stream = null; // logging must never stop the app from starting
        }

        _writer = new Thread(WriterLoop) { IsBackground = true, Name = "Phrazie.Log" };
        _writer.Start();

        var asm = Assembly.GetEntryAssembly();
        Info("App", $"Phrazie {asm?.GetName().Version} starting");
        Info("App", $"OS {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture}), " +
                    $".NET {RuntimeInformation.FrameworkDescription}, pid {Environment.ProcessId}");
    }

    public static void Debug(string category, string message)               => Write(LogLevel.Debug, category, message, null);
    public static void Info (string category, string message)               => Write(LogLevel.Info,  category, message, null);
    public static void Warn (string category, string message, Exception? ex = null) => Write(LogLevel.Warn,  category, message, ex);
    public static void Error(string category, string message, Exception? ex = null) => Write(LogLevel.Error, category, message, ex);
    public static void Fatal(string category, string message, Exception? ex = null) => Write(LogLevel.Fatal, category, message, ex);

    public static void Write(LogLevel level, string category, string message, Exception? ex)
    {
        var line = $"{DateTime.Now:HH:mm:ss.fff} {level,-5} [{category}] (t{Environment.CurrentManagedThreadId}) {message}";
        if (ex is not null) line += Environment.NewLine + ex;

        System.Diagnostics.Debug.WriteLine(line);
        _queue.TryAdd(line); // drop rather than block if the queue is somehow full
    }

    /// <summary>Blocks until queued lines are on disk (used on crash / exit).</summary>
    public static void Flush(TimeSpan timeout)
    {
        var sw = Stopwatch.StartNew();
        while (_queue.Count > 0 && sw.Elapsed < timeout)
            Thread.Sleep(10);
        try { lock (_queue) _stream?.Flush(); } catch { }
    }

    /// <summary>Deletes all but the newest <paramref name="keep"/> files matching the pattern.</summary>
    internal static void Prune(string pattern, int keep) => Prune(LogDirectory, pattern, keep);

    internal static void Prune(string directory, string pattern, int keep)
    {
        try
        {
            foreach (var f in new DirectoryInfo(directory).GetFiles(pattern)
                                                             .OrderByDescending(f => f.CreationTimeUtc)
                                                             .Skip(Math.Max(0, keep)))
                f.Delete();
        }
        catch { }
    }

    private static void WriterLoop()
    {
        foreach (var line in _queue.GetConsumingEnumerable())
        {
            try
            {
                lock (_queue)
                {
                    _stream?.WriteLine(line);
                    while (_queue.TryTake(out var more))
                        _stream?.WriteLine(more);
                    _stream?.Flush();
                }
            }
            catch { }
        }
    }
}
