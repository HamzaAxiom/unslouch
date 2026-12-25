using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Navigation;
using Unslouch.Reminders;

namespace Unslouch.Pages;

/// <summary>Reminder choices. Every change is used and saved straight away.</summary>
public sealed partial class RemindersPage : Page
{
    private readonly ReminderService _reminders = App.Reminders;

    // While the page fills in its controls, their change events must not save anything.
    private bool _ready;

    public RemindersPage()
    {
        InitializeComponent();

        ReminderSettings settings = _reminders.Settings;
        foreach (NumberBox box in new[] { NotificationSecondsBox, BeepSecondsBox, BreakSecondsBox })
        {
            box.Minimum = ReminderSettings.MinSeconds;
            box.Maximum = ReminderSettings.MaxSeconds;
        }
        NotificationSwitch.IsOn = settings.NotificationOn;
        NotificationSecondsBox.Value = settings.NotificationSeconds;
        BeepSwitch.IsOn = settings.BeepOn;
        BeepSecondsBox.Value = settings.BeepExtraSeconds;
        VolumeSlider.Value = settings.BeepVolume;
        BreakSwitch.IsOn = settings.BreakOn;
        BreakSecondsBox.Value = settings.BreakExtraSeconds;
        InterruptSwitch.IsOn = settings.DoNotInterrupt;
        QuietSwitch.IsOn = settings.QuietHoursOn;
        QuietFromPicker.Time = settings.QuietFrom.ToTimeSpan();
        QuietToPicker.Time = settings.QuietTo.ToTimeSpan();

        _ready = true;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _reminders.PauseChanged += UpdateControls;
        UpdateControls();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => _reminders.PauseChanged -= UpdateControls;

    private void Switch_Toggled(object sender, RoutedEventArgs e) => Apply();

    private void VolumeSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e) => Apply();

    private void TimePicker_TimeChanged(object sender, TimePickerValueChangedEventArgs e) => Apply();

    private void NumberBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        // An emptied box gives "not a number", so put the old value back.
        if (double.IsNaN(args.NewValue))
        {
            sender.Value = args.OldValue;
            return;
        }
        Apply();
    }

    private void TestNotificationButton_Click(object sender, RoutedEventArgs e) => _reminders.TestNotification();

    private async void TestBeepButton_Click(object sender, RoutedEventArgs e) => await _reminders.TestBeepAsync();

    private void TestBreakButton_Click(object sender, RoutedEventArgs e) => _reminders.ShowScreenBreak();

    private void ResumeButton_Click(object sender, RoutedEventArgs e) => _reminders.ResumeReminders();

    /// <summary>Copies the controls into the settings and saves them.</summary>
    private void Apply()
    {
        if (!_ready)
        {
            return;
        }
        ReminderSettings settings = _reminders.Settings;
        settings.NotificationOn = NotificationSwitch.IsOn;
        settings.NotificationSeconds = (int)NotificationSecondsBox.Value;
        settings.BeepOn = BeepSwitch.IsOn;
        settings.BeepExtraSeconds = (int)BeepSecondsBox.Value;
        settings.BeepVolume = (int)VolumeSlider.Value;
        settings.BreakOn = BreakSwitch.IsOn;
        settings.BreakExtraSeconds = (int)BreakSecondsBox.Value;
        settings.DoNotInterrupt = InterruptSwitch.IsOn;
        settings.QuietHoursOn = QuietSwitch.IsOn;
        settings.QuietFrom = TimeOnly.FromTimeSpan(QuietFromPicker.Time);
        settings.QuietTo = TimeOnly.FromTimeSpan(QuietToPicker.Time);

        SaveFailedMessage.IsOpen = !settings.Save();
        UpdateControls();
    }

    private void UpdateControls()
    {
        ReminderSettings settings = _reminders.Settings;
        BlockedMessage.IsOpen = !_reminders.CanNotify;
        TestNotificationButton.IsEnabled = _reminders.CanNotify;
        PausedMessage.IsOpen = _reminders.PausedUntil is not null;
        PausedMessage.Title = $"Reminders are paused until {_reminders.PausedUntil:t}";
        BeepSecondsBox.IsEnabled = settings.BeepOn;
        BreakSecondsBox.IsEnabled = settings.BreakOn;
        QuietFromPicker.IsEnabled = settings.QuietHoursOn;
        QuietToPicker.IsEnabled = settings.QuietHoursOn;
        int beepAfter = settings.NotificationSeconds + settings.BeepExtraSeconds;
        BeepSummary.Text = $"Plays a soft chime after {beepAfter} seconds of bad posture in total";
        BreakSummary.Text =
            $"Covers the screen after {beepAfter + settings.BreakExtraSeconds} seconds of bad posture in total, "
            + "until you sit well for 5 seconds. You can always skip it.";
    }
}
