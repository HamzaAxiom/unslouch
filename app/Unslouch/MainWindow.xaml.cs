using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace Unslouch;

/// <summary>Shows the current posture. The layout is in MainWindow.xaml.</summary>
public sealed partial class MainWindow : Window
{
    private readonly FakePostureSource _source = new();
    private bool _paused;

    public MainWindow()
    {
        InitializeComponent();

        // Let our own title bar replace the standard one.
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        Root.Loaded += (_, _) => SetWindowSize(width: 460, height: 620);
        Closed += (_, _) => _source.Stop();

        _source.ReadingReceived += ShowReading;
        _source.Start();
    }

    private void ShowReading(PostureReading reading)
    {
        bool good = reading.Active.Count == 0;
        string status = good ? "Sitting well" : Describe(reading.Active);

        // Only touch the text when it changes, so screen readers do not repeat it.
        if (StatusText.Text != status)
        {
            StatusText.Text = status;
        }
        DetailText.Text = $"for {FormatDuration(reading.Duration)}";
        ShowIcon(good ? GoodIcon : WarningIcon);
    }

    private void NeutralButton_Click(object sender, RoutedEventArgs e) => _source.SetNeutral();

    private void PauseButton_Click(object sender, RoutedEventArgs e)
    {
        _paused = !_paused;
        PauseButton.Content = _paused ? "Resume" : "Pause";
        NeutralButton.IsEnabled = !_paused;

        if (_paused)
        {
            _source.Stop();
            StatusText.Text = "Paused";
            DetailText.Text = "Your posture is not being checked";
            ShowIcon(PausedIcon);
        }
        else
        {
            _source.Start();
        }
    }

    private void ShowIcon(UIElement visibleIcon)
    {
        foreach (UIElement icon in new UIElement[] { GoodIcon, WarningIcon, PausedIcon })
        {
            icon.Visibility = icon == visibleIcon ? Visibility.Visible : Visibility.Collapsed;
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

    private static string FormatDuration(TimeSpan time) =>
        time.TotalMinutes < 1 ? $"{time.Seconds} s" : $"{(int)time.TotalMinutes} min {time.Seconds} s";

    /// <summary>
    /// Window sizes are in real pixels, so multiply by the screen's scaling.
    /// Also make room for the "Text size" setting in Windows, without outgrowing the screen.
    /// </summary>
    private void SetWindowSize(int width, int height)
    {
        double textScale = new UISettings().TextScaleFactor;
        StatusArea.MinHeight = 76 * textScale; // two lines of status text

        double scale = Root.XamlRoot.RasterizationScale;
        double roomy = scale * Math.Min(textScale, 1.3);
        var screen = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.Resize(new(
            Math.Min((int)(width * roomy), screen.Width),
            Math.Min((int)(height * roomy), screen.Height)));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(360 * scale);
            presenter.PreferredMinimumHeight = (int)(480 * scale);
        }
    }
}
