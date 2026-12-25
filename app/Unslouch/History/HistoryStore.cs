using Microsoft.Data.Sqlite;
using Unslouch.Reminders;

namespace Unslouch.History;

/// <summary>Reads and writes the history database. It holds times and posture names, never images.</summary>
public sealed class HistoryStore : IDisposable
{
    private readonly SqliteConnection _db;

    /// <param name="path">The database file, or ":memory:" for one that is never saved.</param>
    /// <exception cref="SqliteException">The file is damaged, or another Unslouch is using it.</exception>
    public HistoryStore(string path)
    {
        _db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            DefaultTimeout = 1,
            Pooling = false,
        }.ToString());
        try
        {
            _db.Open();
            // EXCLUSIVE: a second Unslouch cannot write the same minutes twice.
            Run("PRAGMA locking_mode = EXCLUSIVE");
            Run("PRAGMA journal_mode = WAL");
            Run("""
                CREATE TABLE IF NOT EXISTS segments (
                    id       INTEGER PRIMARY KEY,
                    start_ms INTEGER NOT NULL,  -- milliseconds since 1970, UTC
                    end_ms   INTEGER NOT NULL,
                    kind     TEXT NOT NULL,     -- Tracked or Paused
                    postures TEXT NOT NULL      -- such as "ForwardHead,LateralLean"; empty = sitting well
                );
                CREATE INDEX IF NOT EXISTS segments_by_end ON segments (end_ms);
                CREATE TABLE IF NOT EXISTS reminders (
                    id    INTEGER PRIMARY KEY,
                    at_ms INTEGER NOT NULL,
                    kind  TEXT NOT NULL         -- Notification, Beep or ScreenBreak
                );
                CREATE INDEX IF NOT EXISTS reminders_by_time ON reminders (at_ms);
                PRAGMA user_version = 1;        -- raise this if the tables ever change
                """);
        }
        catch
        {
            _db.Dispose();
            throw;
        }
    }

    /// <summary>Adds the segment, or updates its end if it was saved before. Returns its id.</summary>
    public long Save(Segment segment)
    {
        if (segment.Id != 0)
        {
            Run("UPDATE segments SET end_ms = $end WHERE id = $id", ("$end", Ms(segment.End)), ("$id", segment.Id));
            return segment.Id;
        }
        Run("INSERT INTO segments (start_ms, end_ms, kind, postures) VALUES ($start, $end, $kind, $postures)",
            ("$start", Ms(segment.Start)),
            ("$end", Ms(segment.End)),
            ("$kind", segment.Kind.ToString()),
            ("$postures", string.Join(',', segment.Postures)));
        return (long)Query("SELECT last_insert_rowid()").ExecuteScalar()!;
    }

    public void AddReminder(DateTimeOffset at, Reminder kind) =>
        Run("INSERT INTO reminders (at_ms, kind) VALUES ($at, $kind)", ("$at", Ms(at)), ("$kind", kind.ToString()));

    /// <summary>Everything that overlaps the given time, oldest first.</summary>
    public List<Segment> ReadSegments(DateTimeOffset from, DateTimeOffset to)
    {
        using SqliteCommand query = Query(
            "SELECT id, start_ms, end_ms, kind, postures FROM segments WHERE end_ms > $from AND start_ms < $to ORDER BY start_ms",
            ("$from", Ms(from)), ("$to", Ms(to)));
        using SqliteDataReader row = query.ExecuteReader();
        var segments = new List<Segment>();
        while (row.Read())
        {
            segments.Add(new Segment(
                row.GetInt64(0),
                DateTimeOffset.FromUnixTimeMilliseconds(row.GetInt64(1)),
                DateTimeOffset.FromUnixTimeMilliseconds(row.GetInt64(2)),
                Enum.Parse<SegmentKind>(row.GetString(3)),
                row.GetString(4)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(Enum.Parse<Posture>)
                    .ToArray()));
        }
        return segments;
    }

    /// <summary>Counts notifications only, because a beep or screen break belongs to the notification before it.</summary>
    public int CountReminders(DateTimeOffset from, DateTimeOffset to)
    {
        using SqliteCommand query = Query(
            "SELECT COUNT(*) FROM reminders WHERE at_ms >= $from AND at_ms < $to AND kind = 'Notification'",
            ("$from", Ms(from)), ("$to", Ms(to)));
        return Convert.ToInt32(query.ExecuteScalar());
    }

    /// <summary>When each notification was shown, oldest first.</summary>
    public List<DateTimeOffset> ReadReminderTimes()
    {
        using SqliteCommand query = Query("SELECT at_ms FROM reminders WHERE kind = 'Notification' ORDER BY at_ms");
        using SqliteDataReader row = query.ExecuteReader();
        var times = new List<DateTimeOffset>();
        while (row.Read())
        {
            times.Add(DateTimeOffset.FromUnixTimeMilliseconds(row.GetInt64(0)));
        }
        return times;
    }

    /// <summary>Saves many changes together, which is much faster. If one fails, none are kept.</summary>
    public void InOneGo(Action changes)
    {
        using SqliteTransaction transaction = _db.BeginTransaction();
        changes();
        transaction.Commit();
    }

    public void Dispose() => _db.Dispose();

    private static long Ms(DateTimeOffset time) => time.ToUnixTimeMilliseconds();

    private SqliteCommand Query(string sql, params (string Name, object Value)[] values)
    {
        SqliteCommand command = _db.CreateCommand();
        command.CommandText = sql;
        foreach ((string name, object value) in values)
        {
            command.Parameters.AddWithValue(name, value);
        }
        return command;
    }

    private void Run(string sql, params (string Name, object Value)[] values)
    {
        using SqliteCommand command = Query(sql, values);
        command.ExecuteNonQuery();
    }
}
