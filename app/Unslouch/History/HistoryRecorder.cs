using Microsoft.Data.Sqlite;
using Unslouch.Reminders;

namespace Unslouch.History;

/// <summary>
/// Turns the once-per-second posture updates into segments, and saves them.
/// The current segment is saved again every few seconds, so a crash loses very little.
/// </summary>
public sealed class HistoryRecorder : IDisposable
{
    private static readonly TimeSpan SaveEvery = TimeSpan.FromSeconds(10);

    // A longer gap between updates means the laptop was asleep. That time is left out.
    private static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(10);

    private readonly HistoryStore _store;
    private Segment? _current;
    private DateTimeOffset _lastSaved;

    /// <summary>False if the history could not be opened or written.</summary>
    public bool IsSaving { get; private set; } = true;

    public HistoryRecorder(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            _store = new HistoryStore(path);
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException)
        {
            // Keep the app working. The file is left alone, so nothing in it is lost.
            _store = new HistoryStore(":memory:");
            IsSaving = false;
        }
    }

    /// <summary>Call this on every update, and when pausing or resuming.</summary>
    public void Record(SegmentKind kind, IReadOnlyList<Posture> postures, DateTimeOffset now)
    {
        if (_current is not null)
        {
            // There are no updates while paused, so a gap is normal then.
            bool slept = _current.Kind == SegmentKind.Tracked && now - _current.End > MaxGap;
            bool clockWentBack = now < _current.End;
            if (!slept && !clockWentBack)
            {
                _current = _current with { End = now };
                if (_current.Kind == kind && _current.Postures.SequenceEqual(postures))
                {
                    if (now - _lastSaved >= SaveEvery)
                    {
                        SaveCurrent();
                    }
                    return;
                }
            }
            SaveCurrent();
        }
        _current = new Segment(0, now, now, kind, postures);
        _lastSaved = now;
    }

    public void AddReminder(Reminder kind, DateTimeOffset now) => TryToSave(() => _store.AddReminder(now, kind));

    /// <summary>One local calendar day, cut at midnight and including the current segment.</summary>
    public List<Segment> ReadDay(DateOnly day)
    {
        (DateTimeOffset from, DateTimeOffset to) = LimitsOf(day);
        return Read(from, to)
            .Select(segment => segment with
            {
                Start = segment.Start < from ? from : segment.Start,
                End = segment.End > to ? to : segment.End,
            })
            .ToList();
    }

    public DaySummary Summarize(DateOnly day)
    {
        List<Segment> tracked = ReadDay(day).Where(segment => segment.Kind == SegmentKind.Tracked).ToList();
        (DateTimeOffset from, DateTimeOffset to) = LimitsOf(day);
        return new DaySummary(
            Total(tracked.Where(segment => segment.Postures.Count == 0)),
            Total(tracked),
            _store.CountReminders(from, to));
    }

    /// <summary>Compares your last 7 days with your first 7, over everything saved.</summary>
    public TrendReport ReadTrends(DateOnly today) =>
        TrendReport.Build(Read(DateTimeOffset.MinValue, DateTimeOffset.MaxValue), _store.ReadReminderTimes(), today);

    /// <summary>Only for the demo file. See <see cref="DemoHistory"/>.</summary>
    public void AddDemoHistory(DateOnly today)
    {
        if (IsSaving)
        {
            TryToSave(() => DemoHistory.Fill(_store, today));
        }
    }

    /// <summary>Saves what is still open. Call this when the app closes.</summary>
    public void Finish(DateTimeOffset now)
    {
        if (_current is { Kind: SegmentKind.Paused } && now > _current.End)
        {
            _current = _current with { End = now };
        }
        SaveCurrent();
    }

    public void Dispose() => _store.Dispose();

    /// <summary>Saved segments plus the current one, oldest first.</summary>
    private List<Segment> Read(DateTimeOffset from, DateTimeOffset to)
    {
        List<Segment> segments = _store.ReadSegments(from, to);
        if (_current is not null && _current.End > from && _current.Start < to)
        {
            // The database may hold an older copy of the current segment.
            segments.RemoveAll(segment => segment.Id == _current.Id);
            segments.Add(_current);
        }
        return segments;
    }

    private static TimeSpan Total(IEnumerable<Segment> segments) =>
        segments.Aggregate(TimeSpan.Zero, (sum, segment) => sum + segment.Length);

    /// <summary>From local midnight to the next, also on days when the clocks change.</summary>
    private static (DateTimeOffset From, DateTimeOffset To) LimitsOf(DateOnly day) =>
        (new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue)),
         new DateTimeOffset(day.AddDays(1).ToDateTime(TimeOnly.MinValue)));

    private void SaveCurrent()
    {
        if (_current is null || _current.End <= _current.Start)
        {
            return;
        }
        TryToSave(() => _current = _current with { Id = _store.Save(_current) });
        _lastSaved = _current.End;
    }

    private void TryToSave(Action save)
    {
        try
        {
            save();
        }
        catch (SqliteException)
        {
            // For example a full disk. The Now page shows a message.
            IsSaving = false;
        }
    }
}
