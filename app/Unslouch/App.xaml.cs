using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Unslouch.History;
using Unslouch.Reminders;
using Unslouch.Tray;

namespace Unslouch;

/// <summary>
/// Where the program starts. It opens the main window and starts checking your posture. Closing
/// the window only hides it. The app keeps running in the tray until you quit there.
/// </summary>
public partial class App : Application
{
    // Kept in a field so the window stays alive.
    private Window? _window;
    private TrayService? _tray;
    private bool _quitting;

    /// <summary>Shared by all pages, and keeps running when you switch between them.</summary>
    public static PostureSource Posture { get; } = new();

    public static HistoryRecorder History { get; } = new(AppFolder.PathTo("history.db"));

    public static ReminderService Reminders { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        // The app may be hidden in the tray. Then show that one instead of starting a second.
        AppInstance first = AppInstance.FindOrRegisterForKey(AppFolder.PathTo(""));
        if (!first.IsCurrent)
        {
            AllowSetForegroundWindow(first.ProcessId);
            await first.RedirectActivationToAsync(AppInstance.GetCurrent().GetActivatedEventArgs());
            Process.GetCurrentProcess().Kill(); // nothing was opened yet, so nothing is lost
            return;
        }

        // First in line, so pages and reminders always see history that is up to date.
        Posture.Changed += RecordHistory;
        Reminders = new ReminderService(Posture, History);
        Posture.Open();

        _window = new MainWindow();
        _tray = new TrayService(Posture);
        _tray.OpenRequested += ShowWindow;
        _tray.QuitRequested += Quit;
        // These two arrive on other threads.
        Reminders.NotificationClicked += () => _window.DispatcherQueue.TryEnqueue(ShowWindow);
        first.Activated += (_, _) => _window.DispatcherQueue.TryEnqueue(ShowWindow);

        _window.AppWindow.Closing += (_, e) =>
        {
            if (!_quitting && _tray.IsShown)
            {
                e.Cancel = true;
                _window.AppWindow.Hide();
                ExplainTrayOnce();
            }
        };
        _window.Closed += (_, _) =>
        {
            _tray.Dispose();
            Posture.Changed -= RecordHistory;
            Posture.Dispose();
            Reminders.Dispose();
            History.Finish(DateTimeOffset.Now);
            History.Dispose();
        };
        _window.Activate();
    }

    private void Quit()
    {
        _quitting = true;
        _window?.Close();
    }

    /// <summary>Only the first time ever. An empty file remembers that it was shown.</summary>
    private static void ExplainTrayOnce()
    {
        string marker = AppFolder.PathTo("tray-explained");
        if (File.Exists(marker) || !Reminders.CanNotify)
        {
            return;
        }
        Reminders.ShowStillRunning();
        try
        {
            File.WriteAllBytes(marker, []);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Then it is explained again next time.
        }
    }

    private static void RecordHistory()
    {
        if (Posture.Status.Reading is { } reading)
        {
            History.Record(SegmentKind.Tracked, reading.Active, DateTimeOffset.Now);
        }
        else if (Posture.IsPaused && Posture.Setup.IsDone)
        {
            History.Record(SegmentKind.Paused, [], DateTimeOffset.Now);
        }
        else
        {
            // Nobody in view, or no camera. That time counts as nothing, not as sitting well.
            History.Finish(DateTimeOffset.Now);
        }
    }

    private void ShowWindow()
    {
        if (_window is null)
        {
            return;
        }
        _window.AppWindow.Show();
        if (_window.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
        {
            presenter.Restore();
        }
        _window.BringToFront();
    }

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(uint processId);
}
