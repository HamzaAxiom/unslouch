using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Unslouch.Reminders;

namespace Unslouch;

/// <summary>Where the program starts. It opens the main window and starts the posture data.</summary>
public partial class App : Application
{
    // Kept in a field so the window stays alive.
    private Window? _window;

    /// <summary>Shared by all pages, and keeps running when you switch between them.</summary>
    public static FakePostureSource Posture { get; } = new();

    public static ReminderService Reminders { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Reminders = new ReminderService(Posture);
        Reminders.NotificationClicked += () => _window?.DispatcherQueue.TryEnqueue(ShowWindow);
        Posture.Start();

        _window = new MainWindow();
        _window.Closed += (_, _) =>
        {
            Posture.Pause();
            Reminders.Dispose();
        };
        _window.Activate();
    }

    private void ShowWindow()
    {
        if (_window?.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }
        _window?.Activate();
    }
}
