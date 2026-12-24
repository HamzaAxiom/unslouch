using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Unslouch.History;
using Unslouch.Reminders;

namespace Unslouch;

/// <summary>Where the program starts. It opens the main window and starts the posture data.</summary>
public partial class App : Application
{
    // Kept in a field so the window stays alive.
    private Window? _window;

    /// <summary>Shared by all pages, and keeps running when you switch between them.</summary>
    public static FakePostureSource Posture { get; } = new();

    /// <summary>
    /// Made-up postures are saved in their own file, so they never mix with your real
    /// history. Real data will use "history.db".
    /// </summary>
    public static HistoryRecorder History { get; } = new(AppFolder.PathTo("history-demo.db"));

    public static ReminderService Reminders { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        History.AddDemoHistory(DateOnly.FromDateTime(DateTime.Now));
        // First in line, so pages and reminders always see history that is up to date.
        Posture.Changed += RecordHistory;
        Reminders = new ReminderService(Posture, History);
        Reminders.NotificationClicked += () => _window?.DispatcherQueue.TryEnqueue(ShowWindow);
        Posture.Start();

        _window = new MainWindow();
        _window.Closed += (_, _) =>
        {
            Posture.Changed -= RecordHistory;
            Posture.Pause();
            Reminders.Dispose();
            History.Finish(DateTimeOffset.Now);
            History.Dispose();
        };
        _window.Activate();
    }

    private static void RecordHistory() => History.Record(
        Posture.IsPaused ? SegmentKind.Paused : SegmentKind.Tracked,
        Posture.IsPaused ? [] : Posture.Latest.Active,
        DateTimeOffset.Now);

    private void ShowWindow()
    {
        if (_window?.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }
        _window?.Activate();
    }
}
