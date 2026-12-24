using Unslouch.Reminders;

namespace Unslouch.History;

/// <summary>
/// Makes up 30 days of slowly improving posture, so History and Trends have something to
/// show. Only used for the demo file. Delete this class when real data arrives.
/// </summary>
public static class DemoHistory
{
    private const int DayCount = 30;

    /// <summary>Fills the days before today, unless older days are already there.</summary>
    public static void Fill(HistoryStore store, DateOnly today)
    {
        if (store.ReadSegments(DateTimeOffset.MinValue, StartOf(today.AddDays(-7))).Count > 0)
        {
            return;
        }
        store.InOneGo(() =>
        {
            var random = new Random(1); // the same "random" days every time
            for (int back = DayCount; back >= 1; back--)
            {
                DateOnly day = today.AddDays(-back);
                bool dayOff = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
                bool hasData = store.ReadSegments(StartOf(day), StartOf(day.AddDays(1))).Count > 0;
                if (!dayOff && !hasData)
                {
                    double progress = 1 - (back - 1) / (DayCount - 1.0);
                    AddDay(store, random, day, progress);
                }
            }
        });
    }

    /// <param name="progress">0 on the first day, 1 on the last.</param>
    private static void AddDay(HistoryStore store, Random random, DateOnly day, double progress)
    {
        double goodShare = Between(0.49, 0.69, progress) + (random.NextDouble() - 0.5) * 0.06;
        double secondsToCorrect = Between(40, 18, progress);
        DateTimeOffset now = StartOf(day).AddHours(9).AddMinutes(random.Next(-20, 20));
        DateTimeOffset lunch = StartOf(day).AddHours(12.5).AddMinutes(random.Next(-20, 20));
        DateTimeOffset end = StartOf(day).AddHours(17).AddMinutes(random.Next(-30, 30));
        TimeSpan good = TimeSpan.Zero;
        TimeSpan bad = TimeSpan.Zero;
        bool hadLunch = false;

        while (now < end)
        {
            if (!hadLunch && now >= lunch)
            {
                hadLunch = true;
                Add(SegmentKind.Paused, 15 * 60, []);
                now = now.AddMinutes(35); // away from the desk
            }

            // Bad posture: most is short, some gets a reminder, and a few reminders are ignored.
            double seconds = random.Next(15, 60);
            if (random.NextDouble() < 0.55)
            {
                bool ignored = random.NextDouble() < 0.3;
                seconds = 60 + (ignored ? random.Next(240, 900) : secondsToCorrect * (0.4 + random.NextDouble()));
                store.AddReminder(now.AddSeconds(60), Reminder.Notification);
            }
            Add(SegmentKind.Tracked, seconds, PickPostures(random, progress));
            bad += TimeSpan.FromSeconds(seconds);

            // Then sit well for long enough to reach the share planned for this day.
            double needed = (bad * (goodShare / (1 - goodShare)) - good).TotalSeconds;
            seconds = Math.Max(45, needed * (0.7 + random.NextDouble() * 0.6));
            Add(SegmentKind.Tracked, seconds, []);
            good += TimeSpan.FromSeconds(seconds);
        }

        void Add(SegmentKind kind, double length, IReadOnlyList<Posture> postures)
        {
            store.Save(new Segment(0, now, now.AddSeconds(length), kind, postures));
            now = now.AddSeconds(length);
        }
    }

    /// <summary>Head forward is the most common at first, and improves the most.</summary>
    private static Posture[] PickPostures(Random random, double progress)
    {
        double headForward = Between(0.52, 0.38, progress);
        double pick = random.NextDouble();
        if (pick < headForward)
        {
            return [Posture.ForwardHead];
        }
        return ((pick - headForward) / (1 - headForward)) switch
        {
            < 0.45 => [Posture.SlouchingDown],
            < 0.75 => [Posture.ForwardTorsoLean],
            < 0.90 => [Posture.LateralLean, Posture.ShoulderAsymmetry],
            _ => [Posture.ShoulderAsymmetry],
        };
    }

    private static double Between(double first, double last, double progress) => first + (last - first) * progress;

    private static DateTimeOffset StartOf(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue));
}
