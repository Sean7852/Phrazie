using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Phrazie.Core.Interfaces;
using Phrazie.Desktop.Database;
using Phrazie.Desktop.Diagnostics;
using Phrazie.Desktop.Services;
using Phrazie.Desktop.ViewModels;
using Phrazie.Desktop.Views;
using Phrazie.Engine.Mock;
using Supabase;

namespace Phrazie.Desktop;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        CrashHandler.InstallUiHandler();
        HangWatchdog.Start();

        Services = BuildServices();
        Log.Info("App", "Services built");


        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = Services.GetRequiredService<MainWindowViewModel>()
            };

            desktop.MainWindow.Opened += (_, _) =>
            {
                Log.Info("App", "Main window opened");
                HangWatchdog.DumpsEnabled = true;
                StartDiagnosticsSelfTest();
            };

            desktop.MainWindow.Closed += (_, _) =>
            {
                Log.Info("App", "Main window closed");
                Services.GetRequiredService<ProjectionService>().Close();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Debug-only self-test for the diagnostics. Set PHRAZIE_DIAG_TEST before launching:
    /// "hang" freezes the UI for 8 s (expect a hang-*.dmp), "crash" throws on the UI thread and
    /// "crash-bg" throws on a background thread (expect a crash-*.txt). Fires 3 s after the
    /// main window opens.
    /// </summary>
    [System.Diagnostics.Conditional("DEBUG")]
    private static void StartDiagnosticsSelfTest()
    {
        var mode = Environment.GetEnvironmentVariable("PHRAZIE_DIAG_TEST");
        if (string.IsNullOrEmpty(mode)) return;

        Log.Warn("DiagTest", $"Self-test '{mode}' armed");
        _ = Task.Run(async () =>
        {
            await Task.Delay(3000);
            switch (mode)
            {
                case "hang":
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => Thread.Sleep(8000));
                    break;
                case "crash":
                    Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                        throw new InvalidOperationException("PHRAZIE_DIAG_TEST crash"));
                    break;
                case "crash-bg":
                    new Thread(() => throw new InvalidOperationException("PHRAZIE_DIAG_TEST crash-bg"))
                        { IsBackground = true }.Start();
                    break;
            }
        });
    }

    private static ServiceProvider BuildServices()
    {
        var services = new ServiceCollection();

        // ── Supabase client ────────────────────────────────────────────────────
        var supabase = new Client(
            SupabaseConfig.Url,
            SupabaseConfig.AnonKey,
            new SupabaseOptions { AutoRefreshToken = true, AutoConnectRealtime = false });
        if (FeatureFlags.LoginEnabled)
            supabase.InitializeAsync().GetAwaiter().GetResult();
        services.AddSingleton(supabase);

        // ── Auth services ──────────────────────────────────────────────────────
        services.AddSingleton<ISessionStore, SessionStore>();
        services.AddSingleton<IAuthService,  AuthService>();

        // ── Local database ─────────────────────────────────────────────────────
        services.AddSingleton(_ => new LocalDatabase(LocalDatabase.DefaultPath));

        // ── Core interfaces → SQLite implementations ───────────────────────────
        services.AddSingleton<ICollectionRepository, SqliteCollectionRepository>();
        services.AddSingleton<IClipRepository,        SqliteClipRepository>();
        services.AddSingleton<VideoPlaybackService>();
        services.AddSingleton<IPlaybackService>(sp => sp.GetRequiredService<VideoPlaybackService>());
        services.AddSingleton<IBeatClock,             BeatClock>();
        services.AddSingleton<ITriggerService,         MockTriggerService>();
        services.AddSingleton<ISessionService,         MockSessionService>();
        services.AddSingleton<IHotkeyService,          MockHotkeyService>();

        // ── Desktop services ───────────────────────────────────────────────────
        services.AddSingleton<IFilePickerService,    AvaloniaFilePickerService>();
        services.AddSingleton<TransitionPoolService>();
        services.AddSingleton<ProjectionService>();

        // ── ViewModels ─────────────────────────────────────────────────────────
        services.AddSingleton<LoginViewModel>();
        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<CollectionsViewModel>();
        services.AddTransient<LivePerformanceViewModel>();

        var provider = services.BuildServiceProvider();

        // ── Restore persisted session ──────────────────────────────────────────
        // SetSession decodes the JWT, refreshes it if expired, and populates
        // CurrentUser — no full Session graph serialization needed.
        var tokens = FeatureFlags.LoginEnabled ? SupabaseSessionHandler.Load() : null;
        if (tokens is not null)
        {
            try
            {
                // Run on thread pool to avoid deadlocking the Avalonia sync context
                var restored = Task.Run(() =>
                    supabase.Auth.SetSession(
                        tokens.Value.AccessToken,
                        tokens.Value.RefreshToken,
                        false)).GetAwaiter().GetResult();

                if (restored?.User is not null)
                {
                    if (restored.AccessToken is not null && restored.RefreshToken is not null)
                        SupabaseSessionHandler.Save(restored.AccessToken, restored.RefreshToken);

                    var store = provider.GetRequiredService<ISessionStore>();
                    store.SetUser(new Phrazie.Core.Models.AuthUser
                    {
                        Id    = restored.User.Id    ?? string.Empty,
                        Email = restored.User.Email ?? string.Empty,
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Auth", "Could not restore saved session", ex);
                // Token invalid or network error — user will be asked to sign in
                SupabaseSessionHandler.Destroy();
            }
        }

        return provider;
    }
}
