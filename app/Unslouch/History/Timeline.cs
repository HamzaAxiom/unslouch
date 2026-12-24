namespace Unslouch.History;

public enum TimelineState
{
    Good,
    Bad,
    Paused,
}

/// <summary>A run of neighboring columns with the same state.</summary>
public record TimelineBlock(int Column, int Width, TimelineState State);

/// <summary>
/// Turns a day into columns, one per pixel. Each column shows whatever took up most of its
/// time, so a day with thousands of short segments is still quick to draw.
/// </summary>
public record Timeline(DateTimeOffset From, DateTimeOffset To, IReadOnlyList<TimelineBlock> Blocks)
{
    /// <param name="segments">At least one.</param>
    public static Timeline Build(IReadOnlyList<Segment> segments, int columns)
    {
        // Start and end on whole hours, so the labels below line up.
        DateTimeOffset from = HourAtOrBefore(segments.Min(segment => segment.Start));
        DateTimeOffset end = segments.Max(segment => segment.End);
        DateTimeOffset to = HourAtOrBefore(end);
        if (to < end || to == from)
        {
            to = to.AddHours(1);
        }

        double ticksPerColumn = (double)(to - from).Ticks / columns;
        var time = new double[columns, Enum.GetValues<TimelineState>().Length];
        foreach (Segment segment in segments)
        {
            double start = (segment.Start - from).Ticks / ticksPerColumn;
            double stop = (segment.End - from).Ticks / ticksPerColumn;
            for (int column = (int)start; column < Math.Min(columns, stop); column++)
            {
                time[column, (int)StateOf(segment)] += Math.Min(stop, column + 1) - Math.Max(start, column);
            }
        }

        var blocks = new List<TimelineBlock>();
        for (int column = 0; column < columns; column++)
        {
            if (MostOf(time, column) is not TimelineState state)
            {
                continue;
            }
            if (blocks.LastOrDefault() is { } last && last.State == state && last.Column + last.Width == column)
            {
                blocks[^1] = last with { Width = last.Width + 1 };
            }
            else
            {
                blocks.Add(new TimelineBlock(column, 1, state));
            }
        }
        return new Timeline(from, to, blocks);
    }

    private static TimelineState StateOf(Segment segment) => segment switch
    {
        { Kind: SegmentKind.Paused } => TimelineState.Paused,
        { Postures.Count: 0 } => TimelineState.Good,
        _ => TimelineState.Bad,
    };

    /// <summary>Null if nothing was recorded in this column.</summary>
    private static TimelineState? MostOf(double[,] time, int column)
    {
        TimelineState? best = null;
        double most = 0;
        foreach (TimelineState state in Enum.GetValues<TimelineState>())
        {
            if (time[column, (int)state] > most)
            {
                most = time[column, (int)state];
                best = state;
            }
        }
        return best;
    }

    private static DateTimeOffset HourAtOrBefore(DateTimeOffset time)
    {
        DateTimeOffset local = time.ToLocalTime();
        return local.AddTicks(-(local.Ticks % TimeSpan.TicksPerHour));
    }
}
