namespace Unslouch.History;

public enum SegmentKind
{
    /// <summary>Posture was being checked.</summary>
    Tracked,
    Paused,
}

/// <summary>A stretch of time in which nothing changed, such as "head forward from 9:00 to 9:04".</summary>
/// <param name="Id">The row in the database, or 0 if not saved yet.</param>
/// <param name="Postures">Empty means sitting well, or paused.</param>
public record Segment(
    long Id, DateTimeOffset Start, DateTimeOffset End, SegmentKind Kind, IReadOnlyList<Posture> Postures)
{
    public TimeSpan Length => End - Start;
}

/// <summary>Totals for one day. Tracked leaves out paused time.</summary>
public record DaySummary(TimeSpan SittingWell, TimeSpan Tracked, int Reminders);
