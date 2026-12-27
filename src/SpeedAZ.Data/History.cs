using Microsoft.Data.Sqlite;
using SpeedAZ.Core;

namespace SpeedAZ.Data;

public readonly record struct Snapshot(Guid Session, DateOnly Day, long Sequence, Usage Bytes);
public enum Period { Day, Week, Month }

// Owned by one sampling worker. No adapter identifiers are persisted.
public sealed class History : IDisposable
{
    private readonly SqliteConnection connection;

    public History(string path)
    {
        connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Pooling = false, DefaultTimeout = 2
        }.ToString());
        try
        {
            connection.Open();
            BackupBeforeMigration(path);
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "PRAGMA user_version";
            switch (Convert.ToInt32(command.ExecuteScalar()))
            {
                case 0:
                    command.CommandText = """
                        CREATE TABLE usage (
                          day INTEGER NOT NULL, session TEXT NOT NULL,
                          sequence INTEGER NOT NULL, received TEXT NOT NULL, sent TEXT NOT NULL,
                          PRIMARY KEY(day, session)
                        ) WITHOUT ROWID;
                        PRAGMA user_version = 1;
                        """;
                    command.ExecuteNonQuery();
                    break;
                case 1:
                    break;
                default:
                    throw new InvalidDataException("Unsupported SpeedAZ history version.");
            }
            transaction.Commit();
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private void BackupBeforeMigration(string path)
    {
        using var inspect = connection.CreateCommand();
        inspect.CommandText = "PRAGMA user_version";
        if (Convert.ToInt32(inspect.ExecuteScalar()) != 0) return;
        inspect.CommandText = "SELECT count(*) FROM sqlite_master";
        if (Convert.ToInt64(inspect.ExecuteScalar()) == 0) return;

        // Snapshot SQLite (including any WAL) before changing a populated v0 database.
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var backup = new SqliteConnection(new SqliteConnectionStringBuilder
                   { DataSource = temporary, Pooling = false }.ToString()))
            {
                backup.Open();
                connection.BackupDatabase(backup);
                using var check = backup.CreateCommand();
                check.CommandText = "PRAGMA quick_check";
                if (!Equals("ok", check.ExecuteScalar()))
                    throw new InvalidDataException("History backup failed its integrity check.");
            }
            File.Move(temporary, path + ".before-v1", true);
        }
        finally { File.Delete(temporary); }
    }

    public void Save(IEnumerable<Snapshot> snapshots, DateOnly today, int retentionDays)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(retentionDays, 1);
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        int cutoff = today.DayNumber - retentionDays + 1;
        command.CommandText = "DELETE FROM usage WHERE day < $cutoff";
        command.Parameters.AddWithValue("$cutoff", cutoff);
        command.ExecuteNonQuery();

        foreach (var sample in snapshots)
        {
            if (sample.Day.DayNumber < cutoff) continue;
            command.CommandText = """
                INSERT INTO usage(day, session, sequence, received, sent)
                VALUES ($day, $session, $sequence, $received, $sent)
                ON CONFLICT(day, session) DO UPDATE SET
                  sequence = excluded.sequence, received = excluded.received, sent = excluded.sent
                WHERE excluded.sequence > usage.sequence
                """;
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$day", sample.Day.DayNumber);
            command.Parameters.AddWithValue("$session", sample.Session);
            command.Parameters.AddWithValue("$sequence", sample.Sequence);
            command.Parameters.AddWithValue("$received", sample.Bytes.Download);
            command.Parameters.AddWithValue("$sent", sample.Bytes.Upload);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public static SortedDictionary<DateOnly, Usage> Daily(string path, DateOnly start, DateOnly end)
    {
        if (end < start) throw new ArgumentOutOfRangeException(nameof(end));
        var days = new SortedDictionary<DateOnly, Usage>();
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false, DefaultTimeout = 2
        }.ToString());
        db.Open();
        using var query = db.CreateCommand();
        query.CommandText = "SELECT day, received, sent FROM usage WHERE day BETWEEN $start AND $end";
        query.Parameters.AddWithValue("$start", start.DayNumber);
        query.Parameters.AddWithValue("$end", end.DayNumber);
        using var rows = query.ExecuteReader();
        while (rows.Read())
        {
            var date = DateOnly.FromDayNumber(rows.GetInt32(0));
            days.TryGetValue(date, out var sum);
            days[date] = new(sum.Download + rows.GetDecimal(1), sum.Upload + rows.GetDecimal(2));
        }
        return days;
    }

    public Usage? Read(DateOnly day, Period period, Guid? excludeSession = null)
    {
        var start = period switch
        {
            Period.Day => day,
            Period.Week => day.AddDays(-(((int)day.DayOfWeek + 6) % 7)),
            Period.Month => day.AddDays(1 - day.Day),
            _ => throw new ArgumentOutOfRangeException(nameof(period))
        };
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT received, sent FROM usage WHERE day BETWEEN $start AND $end AND session <> $exclude COLLATE NOCASE";
        command.Parameters.AddWithValue("$exclude", excludeSession?.ToString() ?? "");
        command.Parameters.AddWithValue("$start", start.DayNumber);
        command.Parameters.AddWithValue("$end", day.DayNumber);
        using var reader = command.ExecuteReader();
        if (!reader.HasRows) return null;
        // Decimal text preserves unsigned byte counts beyond SQLite's signed INTEGER range.
        decimal down = 0, up = 0;
        while (reader.Read())
        {
            down += reader.GetDecimal(0);
            up += reader.GetDecimal(1);
        }
        return new Usage(down, up);
    }

    public void Dispose() => connection.Dispose();
}
