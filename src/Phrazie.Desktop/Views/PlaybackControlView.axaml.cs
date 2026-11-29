using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Phrazie.Desktop.ViewModels;

namespace Phrazie.Desktop.Views;

public partial class PlaybackControlView : UserControl
{
    public PlaybackControlView()
    {
        InitializeComponent();
        Focusable = true; // somewhere neutral to park focus after editing the BPM
    }

    // Enter applies the typed BPM (the binding commits on focus loss), Esc throws it away.
    // Either way focus leaves the box so hotkeys (T to tap, Space, ...) work again at once.
    // Focus goes to this control rather than a button, so Space can't "click" anything.
    private void BpmInput_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is LivePerformanceViewModel vm)
            BpmInput.Text = vm.Bpm.ToString("0.#", CultureInfo.CurrentCulture);
        else if (e.Key != Key.Enter)
            return;

        e.Handled = true;
        Focus();
    }
}
