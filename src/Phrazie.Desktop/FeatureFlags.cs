namespace Phrazie.Desktop;

/// <summary>
/// Compile-time switches for features that are built but temporarily turned off.
/// </summary>
public static class FeatureFlags
{
    /// <summary>
    /// When false, the app skips Supabase sign-in entirely: no login screen,
    /// no session restore at startup, and no sign-out card in Settings.
    /// Set back to true to re-enable accounts.
    /// </summary>
    public static readonly bool LoginEnabled = false;
}
