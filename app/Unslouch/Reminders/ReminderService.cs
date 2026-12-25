using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Unslouch.History;

namespace Unslouch.Reminders;

/// <summary>Watches the posture data, and shows the notification or plays the chime when due.</summary>
public sealed class ReminderService : IDisposable
{
    private readonly FakePostureSource _source;
    private readonly HistoryRecorder _history;
    private readonly ReminderTimer _timer = new();
    private readonly Chime _chime = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _registered;

    public ReminderSettings Settings { get; } = ReminderSettings.Load();

    /// <summary>Raised when you click a notification. Not on the UI thread.</summary>
    public event Action? NotificationClicked;

    public ReminderService(FakePostureSource source, HistoryRecorder history)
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

    public void Dispose()
    {
        _source.Changed -= Check;
        _chime.Dispose();
        if (_registered)
        {
            AppNotificationManager.Default.Unregister();
        }
    }

    private void Check()
    {
        if (_source.IsPaused)
        {
            _timer.Reset();
            return;
        }

        PostureReading reading = _source.Latest;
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
    }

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
            .SetAttributionText("Made-up demo data")
            .MuteAudio()
            .BuildNotification();
        // Same tag every time, so a new reminder replaces the old one.
        notification.Tag = "posture";
        AppNotificationManager.Default.Show(notification);
    }
}
