using System.Text.Json;

namespace Unslouch.Reminders;

/// <summary>What you chose on the Reminders page. Saved as a small JSON file.</summary>
public class ReminderSettings
{
    public const int MinSeconds = 5;
    public const int MaxSeconds = 3600;

    public bool NotificationOn { get; set; } = true;
    public int NotificationSeconds { get; set; } = 60;

    public bool BeepOn { get; set; } = true;
    /// <summary>Counted from the moment the notification is due.</summary>
    public int BeepExtraSeconds { get; set; } = 30;
    public int BeepVolume { get; set; } = 45;

    /// <summary>Off unless you choose it, because it covers the whole screen.</summary>
    public bool BreakOn { get; set; }
    /// <summary>Counted from the moment the beep is due.</summary>
    public int BreakExtraSeconds { get; set; } = 60;

    public bool QuietHoursOn { get; set; }
    public TimeOnly QuietFrom { get; set; } = new(20, 0);
    public TimeOnly QuietTo { get; set; } = new(8, 0);

    /// <summary>Also works across midnight, such as 20:00 to 08:00.</summary>
    public bool IsQuietAt(TimeOnly time) => QuietHoursOn && time.IsBetween(QuietFrom, QuietTo);

    private static string FilePath => AppFolder.PathTo("reminders.json");

    /// <summary>Falls back to the defaults if the file is missing or damaged.</summary>
    public static ReminderSettings Load()
    {
        ReminderSettings settings;
        try
        {
            settings = JsonSerializer.Deserialize<ReminderSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            settings = new();
        }
        settings.NotificationSeconds = Math.Clamp(settings.NotificationSeconds, MinSeconds, MaxSeconds);
        settings.BeepExtraSeconds = Math.Clamp(settings.BeepExtraSeconds, MinSeconds, MaxSeconds);
        settings.BreakExtraSeconds = Math.Clamp(settings.BreakExtraSeconds, MinSeconds, MaxSeconds);
        settings.BeepVolume = Math.Clamp(settings.BeepVolume, 0, 100);
        return settings;
    }

    /// <summary>Returns false if the file could not be written.</summary>
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
