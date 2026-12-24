using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.UI.ViewManagement;

namespace Unslouch.Pages;

/// <summary>Shows the current posture. The layout is in NowPage.xaml.</summary>
public sealed partial class NowPage : Page
{
    // Two columns need this much width at normal text size.
    private const double WideWidth = 520;

    private readonly FakePostureSource _source = App.Posture;
    private readonly double _textScale = new UISettings().TextScaleFactor;

    public NowPage()
    {
        InitializeComponent();
        // Larger text needs more room, so it switches to one column sooner.
        SizeChanged += (_, e) =>
            VisualStateManager.GoToState(this, e.NewSize.Width >= WideWidth * _textScale ? "Wide" : "Stacked", false);
    }

    // Listen only while this page is on screen. The source keeps running in the background.
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _source.Changed += Refresh;
        Refresh();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => _source.Changed -= Refresh;

    private void Refresh()
    {
        PauseButton.Content = _source.IsPaused ? "Resume" : "Pause";
        NeutralButton.IsEnabled = !_source.IsPaused;

        DaySummary today = _source.Today;
        GoodTimeText.Text = FormatHours(today.SittingWell);
        GoodShareText.Text = $"{today.SittingWell / today.Tracked:P0} of {FormatHours(today.Tracked)}";
        RemindersText.Text = today.Reminders.ToString();

        if (_source.IsPaused)
        {
            Show("Paused", "Your posture is not being checked", PausedIcon);
            return;
        }

        PostureReading reading = _source.Latest;
        bool good = reading.Active.Count == 0;
        Show(
            good ? "Sitting well" : Describe(reading.Active),
            $"Held for {FormatDuration(reading.Duration)}",
            good ? GoodIcon : WarningIcon);
    }

    private void Show(string status, string detail, UIElement visibleIcon)
    {
        // Only touch the text when it changes, so screen readers do not repeat it.
        if (StatusText.Text != status)
        {
            StatusText.Text = status;
        }
        DetailText.Text = detail;

        foreach (UIElement icon in new UIElement[] { GoodIcon, WarningIcon, PausedIcon })
        {
            icon.Visibility = icon == visibleIcon ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void NeutralButton_Click(object sender, RoutedEventArgs e) => _source.SetNeutral();

    private void PauseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_source.IsPaused)
        {
            _source.Start();
        }
        else
        {
            _source.Pause();
        }
    }

    /// <summary>For example "Leaning sideways, uneven shoulders".</summary>
    private static string Describe(IReadOnlyList<Posture> postures)
    {
        string text = string.Join(", ", postures.Select(posture => posture switch
        {
            Posture.ForwardHead => "head forward",
            Posture.ForwardTorsoLean => "leaning in",
            Posture.SlouchingDown => "slouching down",
            Posture.LateralLean => "leaning sideways",
            Posture.ShoulderAsymmetry => "uneven shoulders",
            _ => posture.ToString(),
        }));
        return char.ToUpper(text[0]) + text[1..];
    }

    private static string FormatHours(TimeSpan time) => $"{(int)time.TotalHours} h {time.Minutes} min";

    private static string FormatDuration(TimeSpan time) =>
        time.TotalMinutes < 1 ? $"{time.Seconds} s" : $"{(int)time.TotalMinutes} min {time.Seconds} s";
}
