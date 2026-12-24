namespace Unslouch;

public static class TimeText
{
    /// <summary>For example "12 s", "4 min 5 s", "25 min" or "6 h 10 min".</summary>
    public static string Duration(TimeSpan time) => time switch
    {
        { TotalMinutes: < 1 } => $"{time.Seconds} s",
        { TotalMinutes: < 10 } => $"{time.Minutes} min {time.Seconds} s",
        { TotalHours: < 1 } => $"{time.Minutes} min",
        _ => $"{(int)time.TotalHours} h {time.Minutes} min",
    };
}
