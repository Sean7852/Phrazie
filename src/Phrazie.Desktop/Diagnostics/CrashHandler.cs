using System.Text;
using Avalonia.Threading;

namespace Phrazie.Desktop.Diagnostics;

/// <summary>
/// Records unhandled exceptions from every source (.NET threads, the Avalonia UI thread and
/// un-awaited tasks) to the log and to a crash-*.txt report before the process goes down.
/// </summary>
public static class CrashHandler
{
    private static int _fatalReported;

    /// <summary>Call first thing in Main, before Avalonia starts.</summary>
    public static void InstallProcessHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            ReportFatal("unhandled exception", e.ExceptionObject as Exception);

        // Exceptions in fire-and-forget tasks (`_ = SomethingAsync()`). They don't kill the
        // app, but they usually mean something silently stopped working, so log them.
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("Task", "Unobserved task exception", e.Exception);
            e.SetObserved();
        };

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            Log.Info("App", "Process exiting");
            Log.Flush(TimeSpan.FromSeconds(1));
        };
    }

    /// <summary>Call once Avalonia's dispatcher exists (OnFrameworkInitializationCompleted).</summary>
    public static void InstallUiHandler()
    {
        // Avalonia raises this before the exception tears the app down. We leave Handled
        // false so behaviour is unchanged — this only records what happened.
        Dispatcher.UIThread.UnhandledException += (_, e) =>
            ReportFatal("unhandled UI-thread exception", e.Exception);
    }

    private static void ReportFatal(string kind, Exception? ex)
    {
        if (Interlocked.Exchange(ref _fatalReported, 1) == 1) return;

        Log.Fatal("Crash", $"Phrazie is going down: {kind}", ex);

        try
        {
            Directory.CreateDirectory(Log.LogDirectory);
            Log.Prune("crash-*.txt", Log.KeepRuns - 1);

            var sb = new StringBuilder()
                .AppendLine($"Phrazie crash report - {DateTime.Now:yyyy-MM-dd HH:mm:ss}")
                .AppendLine($"Kind:     {kind}")
                .AppendLine($"OS:       {System.Runtime.InteropServices.RuntimeInformation.OSDescription}")
                .AppendLine($"Runtime:  {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}")
                .AppendLine($"Log file: {Log.CurrentFile}")
                .AppendLine()
                .AppendLine(ex?.ToString() ?? "(no exception object)");

            File.WriteAllText(Path.Combine(Log.LogDirectory, $"crash-{DateTime.Now:yyyyMMdd-HHmmss}.txt"), sb.ToString());
        }
        catch { }

        Log.Flush(TimeSpan.FromSeconds(2));
    }
}
