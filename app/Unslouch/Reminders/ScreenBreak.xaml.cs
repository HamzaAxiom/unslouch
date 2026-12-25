using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinRT.Interop;

namespace Unslouch.Reminders;

/// <summary>
/// Covers the screen until you sit well for 5 seconds. It never locks you out: Skip, Escape
/// and switching to another program all work.
/// </summary>
public sealed partial class ScreenBreak : Window
{
    private static readonly TimeSpan SitWellFor = TimeSpan.FromSeconds(5);

    private readonly FakePostureSource _source;
    private readonly Stopwatch _open = Stopwatch.StartNew();
    private readonly FrontWatcher _front;

    public event Action? PauseRequested;

    public ScreenBreak(FakePostureSource source)
    {
        InitializeComponent();
        _source = source;
        _source.Changed += Check;
        _front = new FrontWatcher(WindowNative.GetWindowHandle(this));
        _front.OtherWindowInFront += Close;
        Closed += (_, _) =>
        {
            _source.Changed -= Check;
            _front.Stop();
        };
        ShowProgress();
    }

    /// <summary>Covers the screen you are working on. Other screens stay as they are.</summary>
    public void Open()
    {
        WindowId inFront = Win32Interop.GetWindowIdFromWindow(GetForegroundWindow());
        RectInt32 screen = DisplayArea.GetFromWindowId(inFront, DisplayAreaFallback.Primary).OuterBounds;
        AppWindow.Move(new PointInt32(screen.X, screen.Y));
        AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        // While you type in another program, Windows may keep that one active. Being topmost
        // makes sure you still see the break, instead of it opening behind your work.
        SetWindowPos(WindowNative.GetWindowHandle(this), Topmost, 0, 0, 0, 0, KeepPlaceAndSize);
        this.BringToFront();
        _front.Start();
    }

    private void Check()
    {
        if (_source.IsPaused || WellFor() >= SitWellFor)
        {
            Close();
            return;
        }
        ShowProgress();
    }

    /// <summary>Only counts time since the break started.</summary>
    private TimeSpan WellFor()
    {
        PostureReading reading = _source.Latest;
        if (reading.Active.Count > 0)
        {
            return TimeSpan.Zero;
        }
        return reading.Duration < _open.Elapsed ? reading.Duration : _open.Elapsed;
    }

    private void ShowProgress()
    {
        PostureReading reading = _source.Latest;
        bool good = reading.Active.Count == 0;
        string status = _source.IsPaused ? "Paused" : reading.Describe();
        // Only touch the text when it changes, so screen readers do not repeat it.
        if (StatusText.Text != status)
        {
            StatusText.Text = status;
        }
        DetailText.Text = $"{(int)WellFor().TotalSeconds} of {SitWellFor.TotalSeconds} seconds";
        GoodFigure.Visibility = good ? Visibility.Visible : Visibility.Collapsed;
        WarningFigure.Visibility = good ? Visibility.Collapsed : Visibility.Visible;

        // One dash as long as the filled part. Dashes are measured in line widths.
        double around = Math.PI * (RingArea.Width - Ring.StrokeThickness);
        double filled = around * (WellFor() / SitWellFor) / Ring.StrokeThickness;
        Ring.StrokeDashArray = new DoubleCollection { filled, around };
    }

    private void Scroller_Loaded(object sender, RoutedEventArgs e) => Scroller.Focus(FocusState.Programmatic);

    private void Escape_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        Close();
    }

    private void SkipButton_Click(object sender, RoutedEventArgs e) => Close();

    private void PauseButton_Click(object sender, RoutedEventArgs e)
    {
        PauseRequested?.Invoke();
        Close();
    }

    private const nint Topmost = -1; // HWND_TOPMOST
    private const uint KeepPlaceAndSize = 0x0013; // SWP_NOSIZE, SWP_NOMOVE and SWP_NOACTIVATE

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
}
