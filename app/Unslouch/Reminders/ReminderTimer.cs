namespace Unslouch.Reminders;

[Flags]
public enum Reminder
{
    None = 0,
    Notification = 1,
    Beep = 2,
    ScreenBreak = 4,
}

/// <summary>
/// Decides when a reminder is due. It only does the counting, with no sound or
/// windows, so it is easy to test.
/// </summary>
public class ReminderTimer
{
    // A longer gap between updates means the laptop was asleep.
    private static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(10);

    private TimeSpan? _badSince;
    private TimeSpan _lastUpdate;
    private Reminder _given;

    /// <summary>Call this on every posture update.</summary>
    /// <param name="isBad">True for any bad posture. Changing from one to another keeps counting.</param>
    /// <param name="now">A clock that only moves forward.</param>
    /// <param name="timeOfDay">The time on the wall, for quiet hours.</param>
    /// <returns>What to do now. Each reminder comes once, until you sit well again.</returns>
    public Reminder Update(bool isBad, TimeSpan now, TimeOnly timeOfDay, ReminderSettings settings)
    {
        if (now - _lastUpdate > MaxGap)
        {
            Reset();
        }
        _lastUpdate = now;

        if (!isBad)
        {
            Reset();
            return Reminder.None;
        }

        _badSince ??= now;
        if (settings.IsQuietAt(timeOfDay))
        {
            return Reminder.None;
        }

        double held = (now - _badSince.Value).TotalSeconds;
        Reminder due = Reminder.None;
        if (settings.NotificationOn && held >= settings.NotificationSeconds)
        {
            due |= Reminder.Notification;
        }
        if (settings.BeepOn && held >= settings.NotificationSeconds + settings.BeepExtraSeconds)
        {
            due |= Reminder.Beep;
        }
        if (settings.BreakOn
            && held >= settings.NotificationSeconds + settings.BeepExtraSeconds + settings.BreakExtraSeconds)
        {
            due |= Reminder.ScreenBreak;
        }

        Reminder fresh = due & ~_given;
        _given |= fresh;
        return fresh;
    }

    public void Reset()
    {
        _badSince = null;
        _given = Reminder.None;
    }
}
