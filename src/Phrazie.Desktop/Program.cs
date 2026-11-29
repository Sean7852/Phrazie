using Avalonia;
using System;

namespace Phrazie.Desktop;

sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        // Diagnostics first, so even a crash during start-up is recorded.
        Diagnostics.Log.Initialize();
        Diagnostics.CrashHandler.InstallProcessHandlers();

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .AfterSetup(_ => Avalonia.Logging.Logger.Sink = new Diagnostics.AvaloniaLogSink());
}
