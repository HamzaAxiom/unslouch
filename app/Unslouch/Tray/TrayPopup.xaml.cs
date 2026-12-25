using System.Diagnostics;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Unslouch.History;
using Windows.Graphics;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace Unslouch.Tray;

/// <summary>The small status window that opens from the tray icon. It hides when you click elsewhere.</summary>
public sealed partial class TrayPopup : Window
{
    private const double BodyWidth = 320;
    private const double ScreenMargin = 12;

    // Clicking the icon while this is open first hides it, because the taskbar comes to the
    // front, and then counts as a click. Without a short wait it would open again right away.
    private static readonly TimeSpan IgnoreClicksFor = TimeSpan.FromMilliseconds(300);

    private readonly FakePostureSource _source = App.Posture;
    private readonly Stopwatch _sinceChange = Stopwatch.StartNew();
    private readonly FrontWatcher _front;
    private RectInt32? _icon;

    public event Action? OpenRequested;

    public TrayPopup()
    {
        InitializeComponent();
        // Larger text needs more room, but not all of the extra size.
        Body.Width = BodyWidth * (1 + (new UISettings().TextScaleFactor - 1) / 2);

        AppWindow.SetPresenter(OverlappedPresenter.CreateForContextMenu());
        AppWindow.IsShownInSwitchers = false;
        // Off screen until the first layout, when the right size is known.
        AppWindow.Move(new PointInt32(-10000, -10000));

        _front = new FrontWatcher(WindowNative.GetWindowHandle(this));
        _front.OtherWindowInFront += Hide;
        Closed += (_, _) =>
        {
            _front.Stop();
            _source.Changed -= Refresh;
        };
    }

    /// <param name="icon">Where the tray icon is, if known.</param>
    public void Toggle(RectInt32? icon)
    {
        if (_sinceChange.Elapsed < IgnoreClicksFor)
        {
            return;
        }
        if (AppWindow.IsVisible)
        {
            Hide();
            return;
        }

        _icon = icon;
        _source.Changed += Refresh;
        Refresh();
        Place();
        AppWindow.Show();
        this.BringToFront();
        _front.Start();
        _sinceChange.Restart();
    }

    private void Hide()
    {
        if (AppWindow.IsVisible)
        {
            _source.Changed -= Refresh;
            _front.Stop();
            AppWindow.Hide();
            _sinceChange.Restart();
        }
    }

    private void Refresh()
    {
        bool paused = _source.IsPaused;
        PostureReading reading = _source.Latest;
        StatusText.Text = paused ? "Paused" : reading.Describe();
        DetailText.Text = paused ? "Your posture is not being checked" : $"Held for {TimeText.Duration(reading.Duration)}";
        PauseButton.Content = paused ? "Resume" : "Pause";

        DaySummary today = App.History.Summarize(DateOnly.FromDateTime(DateTime.Now));
        TodayText.Text = $"Sitting well today: {TimeText.Duration(today.SittingWell)}";

        bool good = reading.Active.Count == 0;
        ShowIf(GoodIcon, !paused && good);
        ShowIf(WarningIcon, !paused && !good);
        ShowIf(PausedIcon, paused);

        static void ShowIf(UIElement icon, bool show) =>
            icon.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Fits the window around its content, next to the tray icon and inside the screen.</summary>
    private void Place()
    {
        if (Body.ActualHeight == 0)
        {
            return; // no layout yet, Body_SizeChanged follows
        }
        DisplayArea display = _icon is { } known
            ? DisplayArea.GetFromRect(known, DisplayAreaFallback.Nearest)
            : DisplayArea.Primary;
        RectInt32 screen = display.WorkArea;
        // Without a position, use the bottom right corner, where the clock usually is.
        RectInt32 icon = _icon ?? new RectInt32(screen.X + screen.Width, screen.Y + screen.Height, 0, 0);

        double scale = Body.XamlRoot.RasterizationScale;
        int margin = (int)(ScreenMargin * scale);
        int width = Math.Min((int)Math.Ceiling(Body.ActualWidth * scale), screen.Width - 2 * margin);
        int height = Math.Min((int)Math.Ceiling(Body.ActualHeight * scale), screen.Height - 2 * margin);
        int x = icon.X + (icon.Width - width) / 2;
        int y = icon.Y - height - margin;
        AppWindow.MoveAndResize(new RectInt32(
            Math.Clamp(x, screen.X + margin, screen.X + screen.Width - width - margin),
            Math.Clamp(y, screen.Y + margin, screen.Y + screen.Height - height - margin),
            width,
            height));
    }

    private void Body_SizeChanged(object sender, SizeChangedEventArgs e) => Place();

    private void Escape_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        Hide();
    }

    private void PauseButton_Click(object sender, RoutedEventArgs e) => _source.TogglePause();

    private void OpenButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        OpenRequested?.Invoke();
    }
}
