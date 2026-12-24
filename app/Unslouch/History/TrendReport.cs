namespace Unslouch.History;

/// <summary>Totals for one local calendar day.</summary>
public class DayStats(DateOnly day)
{
    public DateOnly Day { get; } = day;
    public TimeSpan Tracked { get; set; }
    public TimeSpan SittingWell { get; set; }
    public Dictionary<Posture, TimeSpan> ByPosture { get; } = [];

    public double GoodShare => SittingWell / Tracked;
}

/// <summary>Seven days put together. Shares go from 0 to 1.</summary>
/// <param name="CorrectionTime">The middle time from a reminder to sitting well, or null without reminders.</param>
public record WeekStats(double GoodShare, IReadOnlyDictionary<Posture, double> Shares, TimeSpan? CorrectionTime);

/// <summary>
/// Compares your last 7 days with your first 7. Both are null until there is enough
/// data to compare fairly.
/// </summary>
public record TrendReport(IReadOnlyList<DayStats> Days, WeekStats? FirstWeek, WeekStats? LastWeek)
{
    /// <summary>Shorter days are left out, because a few minutes say little about a day.</summary>
    public static readonly TimeSpan MinimumDay = TimeSpan.FromMinutes(10);

    public const int MinimumDaysPerWeek = 3;

    // Segments this close together count as one unbroken stretch.
    private static readonly TimeSpan Unbroken = TimeSpan.FromSeconds(10);

    /// <summary>The first day on which the two weeks no longer overlap.</summary>
    public DateOnly? ReadyOn => Days.Count > 0 ? Days[0].Day.AddDays(13) : null;

    /// <param name="segments">Oldest first.</param>
    /// <param name="reminders">When each notification was shown, oldest first.</param>
    public static TrendReport Build(
        IReadOnlyList<Segment> segments, IReadOnlyList<DateTimeOffset> reminders, DateOnly today)
    {
        List<DayStats> days = SplitIntoDays(segments).Where(day => day.Tracked >= MinimumDay).ToList();
        var report = new TrendReport(days, null, null);
        if (report.ReadyOn is not { } readyOn || today < readyOn)
        {
            return report;
        }

        DateOnly first = days[0].Day;
        List<(DateOnly Day, TimeSpan Time)> corrections = CorrectionTimes(segments, reminders);
        WeekStats? firstWeek = Week(first, first.AddDays(6));
        WeekStats? lastWeek = Week(today.AddDays(-6), today);
        return firstWeek is null || lastWeek is null
            ? report
            : report with { FirstWeek = firstWeek, LastWeek = lastWeek };

        WeekStats? Week(DateOnly from, DateOnly to)
        {
            List<DayStats> week = days.Where(day => day.Day >= from && day.Day <= to).ToList();
            if (week.Count < MinimumDaysPerWeek)
            {
                return null;
            }
            TimeSpan tracked = Sum(week.Select(day => day.Tracked));
            return new WeekStats(
                Sum(week.Select(day => day.SittingWell)) / tracked,
                Enum.GetValues<Posture>().ToDictionary(
                    posture => posture,
                    posture => Sum(week.Select(day => day.ByPosture.GetValueOrDefault(posture))) / tracked),
                Median(corrections.Where(c => c.Day >= from && c.Day <= to).Select(c => c.Time)));
        }
    }

    private static List<DayStats> SplitIntoDays(IEnumerable<Segment> segments)
    {
        var days = new SortedDictionary<DateOnly, DayStats>();
        foreach (Segment segment in segments.Where(segment => segment.Kind == SegmentKind.Tracked))
        {
            DateTimeOffset start = segment.Start;
            while (start < segment.End)
            {
                DateOnly day = LocalDay(start);
                var midnight = new DateTimeOffset(day.AddDays(1).ToDateTime(TimeOnly.MinValue));
                DateTimeOffset end = segment.End < midnight ? segment.End : midnight;
                if (!days.TryGetValue(day, out DayStats? stats))
                {
                    days[day] = stats = new DayStats(day);
                }

                TimeSpan length = end - start;
                stats.Tracked += length;
                if (segment.Postures.Count == 0)
                {
                    stats.SittingWell += length;
                }
                foreach (Posture posture in segment.Postures)
                {
                    stats.ByPosture[posture] = stats.ByPosture.GetValueOrDefault(posture) + length;
                }
                start = end;
            }
        }
        return [.. days.Values];
    }

    /// <summary>
    /// How long it took to sit well after each reminder. Left out if you paused or left
    /// first, because then nobody knows.
    /// </summary>
    private static List<(DateOnly Day, TimeSpan Time)> CorrectionTimes(
        IReadOnlyList<Segment> segments, IReadOnlyList<DateTimeOffset> reminders)
    {
        var times = new List<(DateOnly, TimeSpan)>();
        int index = 0;
        foreach (DateTimeOffset reminder in reminders)
        {
            while (index < segments.Count && segments[index].End < reminder)
            {
                index++;
            }
            for (int i = index; i < segments.Count; i++)
            {
                Segment segment = segments[i];
                DateTimeOffset previousEnd = i == index ? reminder : segments[i - 1].End;
                if (segment.Kind != SegmentKind.Tracked || segment.Start - previousEnd > Unbroken)
                {
                    break;
                }
                if (segment.Postures.Count == 0)
                {
                    TimeSpan time = segment.Start - reminder;
                    times.Add((LocalDay(reminder), time > TimeSpan.Zero ? time : TimeSpan.Zero));
                    break;
                }
            }
        }
        return times;
    }

    private static TimeSpan? Median(IEnumerable<TimeSpan> times)
    {
        List<TimeSpan> sorted = [.. times.Order()];
        return sorted.Count == 0 ? null : (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2;
    }

    private static TimeSpan Sum(IEnumerable<TimeSpan> times) =>
        times.Aggregate(TimeSpan.Zero, (sum, time) => sum + time);

    private static DateOnly LocalDay(DateTimeOffset time) => DateOnly.FromDateTime(time.LocalDateTime);
}
