using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Unslouch.History;

namespace Unslouch.Reminders;

/// <summary>Watches the posture data, and shows the notification, chime or screen break when due.</summary>
public sealed class ReminderService : IDisposable
{
    private const int Locked = 1; // from SHQueryUserNotificationState, also a screen saver

    private static readonly TimeSpan PauseLength = TimeSpan.FromMinutes(30);

    private readonly PostureSource _source;
    private readonly HistoryRecorder _history;
    private readonly ReminderTimer _timer = new();
    private readonly Chime _chime = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _registered;
    private ScreenBreak? _break;

    public ReminderSettings Settings { get; } = ReminderSettings.Load();

    /// <summary>Raised when you click a notification. Not on the UI thread.</summary>
    public event Action? NotificationClicked;

    /// <summary>Set by "Pause reminders for 30 minutes". Your posture is still recorded meanwhile.</summary>
    public DateTime? PausedUntil { get; private set; }

    public event Action? PauseChanged;

    public ReminderService(PostureSource source, HistoryRecorder history)
    {
        _source = source;
        _history = history;
        _source.Changed += Check;
        RegisterForNotifications();
    }

    /// <summary>False if notifications for this app are turned off in Windows.</summary>
    public bool CanNotify =>
        _registered && AppNotificationManager.Default.Setting == AppNotificationSetting.Enabled;

    public void TestNotification() => ShowNotification("Test notification", "This is how a reminder looks.");

    /// <summary>Explains where the app went after you close its window.</summary>
    public void ShowStillRunning() => ShowNotification(
        "Unslouch is still running", "Find it next to the clock. Right-click its icon to quit.");

    public Task TestBeepAsync() => _chime.PlayAsync(Settings.BeepVolume);

    /// <summary>Also used by the Test button. Does nothing if a break is already open.</summary>
    public void ShowScreenBreak()
    {
        if (_break is not null)
        {
            return;
        }
        _break = new ScreenBreak(_source);
        _break.PauseRequested += () => SetPause(DateTime.Now + PauseLength);
        _break.Closed += (_, _) => _break = null;
        _break.Open();
    }

    public void ResumeReminders() => SetPause(null);

    public void Dispose()
    {
        _source.Changed -= Check;
        _break?.Close();
        _chime.Dispose();
        if (_registered)
        {
            AppNotificationManager.Default.Unregister();
        }
    }

    private void Check()
    {
        if (DateTime.Now >= PausedUntil)
        {
            ResumeReminders();
        }
        if (_source.Status.Reading is not { } reading || PausedUntil is not null)
        {
            _timer.Reset();
            return;
        }
        // Afterwards the seconds start again from zero, so nothing pops up right after a call.
        // An open screen break is full-screen too, but must not count as an app.
        if (Settings.DoNotInterrupt && reading.Active.Count > 0 && _break is null
            && (IsFullScreenAppOpen() || Microphone.IsInUse()))
        {
            _timer.Reset();
            return;
        }

        Reminder due = _timer.Update(
            reading.Active.Count > 0, _clock.Elapsed, TimeOnly.FromDateTime(DateTime.Now), Settings);

        if (due.HasFlag(Reminder.Notification))
        {
            ShowNotification(reading.Describe(), "Sit back when you are ready.");
            _history.AddReminder(Reminder.Notification, DateTimeOffset.Now);
        }
        if (due.HasFlag(Reminder.Beep))
        {
            _ = _chime.PlayAsync(Settings.BeepVolume);
            _history.AddReminder(Reminder.Beep, DateTimeOffset.Now);
        }
        if (due.HasFlag(Reminder.ScreenBreak) && ReadScreenState() != Locked)
        {
            ShowScreenBreak();
            _history.AddReminder(Reminder.ScreenBreak, DateTimeOffset.Now);
        }
    }

    private void SetPause(DateTime? until)
    {
        PausedUntil = until;
        PauseChanged?.Invoke();
    }

    /// <summary>A full-screen video or game, or a presentation.</summary>
    private static bool IsFullScreenAppOpen() => ReadScreenState() is 2 or 3 or 4;

    private static int ReadScreenState() => SHQueryUserNotificationState(out int state) == 0 ? state : 0;

    private void RegisterForNotifications()
    {
        try
        {
            // The click handler must be added before registering.
            AppNotificationManager.Default.NotificationInvoked += (_, _) => NotificationClicked?.Invoke();
            AppNotificationManager.Default.Register();
            _registered = true;
        }
        catch (COMException)
        {
            // The Reminders page shows a message when CanNotify is false.
        }
    }

    private void ShowNotification(string title, string message)
    {
        if (!CanNotify)
        {
            return;
        }
        AppNotification notification = new AppNotificationBuilder()
            .AddText(title)
            .AddText(message)
            .MuteAudio()
            .BuildNotification();
        // Same tag every time, so a new reminder replaces the old one.
        notification.Tag = "posture";
        AppNotificationManager.Default.Show(notification);
    }

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);
}
