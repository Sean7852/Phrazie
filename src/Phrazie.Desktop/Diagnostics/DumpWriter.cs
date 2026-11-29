using Microsoft.Diagnostics.NETCore.Client;

namespace Phrazie.Desktop.Diagnostics;

/// <summary>
/// Writes a memory dump of this process using the .NET runtime's own dump tool
/// (works on Windows and macOS). Open one with Visual Studio, WinDbg, or
/// `dotnet-dump analyze &lt;file&gt;` then `clrstack -all` to see every thread's stack.
/// </summary>
public static class DumpWriter
{
    public const int KeepDumps = 3;

    private static int _writing;

    /// <returns>The dump path, or null if it could not be written.</returns>
    public static string? TryWrite(string reason)
    {
        // Only one dump at a time; a second request while one is in progress is dropped.
        if (Interlocked.Exchange(ref _writing, 1) == 1) return null;
        try
        {
            Directory.CreateDirectory(Log.LogDirectory);
            Log.Prune("*.dmp", KeepDumps - 1);

            var path = Path.Combine(Log.LogDirectory, $"{reason}-{DateTime.Now:yyyyMMdd-HHmmss}.dmp");

            // "Normal" = every thread's stack (managed and native) without the whole heap,
            // so files stay small (tens of MB instead of the GBs decoded video frames would add).
            new DiagnosticsClient(Environment.ProcessId).WriteDump(DumpType.Normal, path, logDumpGeneration: false);

            Log.Info("Diagnostics", $"Wrote {reason} dump: {path}");
            return path;
        }
        catch (Exception ex)
        {
            Log.Error("Diagnostics", $"Could not write {reason} dump", ex);
            return null;
        }
        finally
        {
            Interlocked.Exchange(ref _writing, 0);
        }
    }
}
