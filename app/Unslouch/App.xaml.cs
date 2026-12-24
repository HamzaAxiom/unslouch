using Microsoft.UI.Xaml;

namespace Unslouch;

/// <summary>Where the program starts. It opens the main window and starts the posture data.</summary>
public partial class App : Application
{
    // Kept in a field so the window stays alive.
    private Window? _window;

    /// <summary>Shared by all pages, and keeps running when you switch between them.</summary>
    public static FakePostureSource Posture { get; } = new();

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Posture.Start();
        _window = new MainWindow();
        _window.Closed += (_, _) => Posture.Pause();
        _window.Activate();
    }
}
