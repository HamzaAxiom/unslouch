using Microsoft.UI.Xaml;

namespace Unslouch;

/// <summary>Where the program starts. It only opens the main window.</summary>
public partial class App : Application
{
    // Kept in a field so the window stays alive.
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }
}
