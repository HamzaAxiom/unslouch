using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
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
        foreach (NumberBox box in new[] { NotificationSecondsBox, BeepSecondsBox })
        {
            box.Minimum = ReminderSettings.MinSeconds;
            box.Maximum = ReminderSettings.MaxSeconds;
        }
        NotificationSwitch.IsOn = settings.NotificationOn;
        NotificationSecondsBox.Value = settings.NotificationSeconds;
        BeepSwitch.IsOn = settings.BeepOn;
        BeepSecondsBox.Value = settings.BeepExtraSeconds;
        VolumeSlider.Value = settings.BeepVolume;
        QuietSwitch.IsOn = settings.QuietHoursOn;
        QuietFromPicker.Time = settings.QuietFrom.ToTimeSpan();
        QuietToPicker.Time = settings.QuietTo.ToTimeSpan();

        _ready = true;
        UpdateControls();
    }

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
        BeepSecondsBox.IsEnabled = settings.BeepOn;
        QuietFromPicker.IsEnabled = settings.QuietHoursOn;
        QuietToPicker.IsEnabled = settings.QuietHoursOn;
        BeepSummary.Text =
            $"Plays a soft chime after {settings.NotificationSeconds + settings.BeepExtraSeconds} seconds of bad posture in total";
    }
}
