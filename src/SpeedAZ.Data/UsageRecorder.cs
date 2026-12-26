using System.Diagnostics;
using Microsoft.Data.Sqlite;
using SpeedAZ.Core;

namespace SpeedAZ.Data;

// Serialized by the monitoring loop. Keep only the newest dirty snapshot per day.
public sealed class UsageRecorder(string directory, int retentionDays) : IDisposable
{
    private readonly Session session = new();
    private readonly Guid id = Guid.NewGuid();
    private readonly Dictionary<DateOnly, Snapshot> pending = [];
    private readonly Stopwatch elapsed = new();
    private History? history;
    private FileStream? lease;
    private bool sessionOnly;
    private DateOnly? loaded;
    private Usage? prior;
    public Usage? SessionTotal => session.Total;
    public Usage? Today { get; private set; }
    public bool StorageError { get; private set; }

    public void Observe(long sequence, DateOnly day, Reading reading)
    {
        if (session.Record(sequence, day, reading) && !sessionOnly)
            pending[day] = new(id, day, sequence, session.On(day)!.Value);

        if (!elapsed.IsRunning || elapsed.Elapsed >= TimeSpan.FromSeconds(10) ||
            (loaded != day && !StorageError))
            Flush(day);

        var current = session.On(day);
        Today = StorageError || (prior == null && current == null) ? null :
            new Usage((prior?.Download ?? 0) + (current?.Download ?? 0),
                      (prior?.Upload ?? 0) + (current?.Upload ?? 0));
    }

    public void Flush(DateOnly day)
    {
        if (sessionOnly) return;
        try
        {
            Directory.CreateDirectory(directory);
            lease ??= new FileStream(Path.Combine(directory, "history.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
            history ??= new History(Path.Combine(directory, "usage.db"));
            if (loaded != day)
            {
                prior = history.Read(day, Period.Day, id);
                loaded = day;
            }
            history.Save(pending.Values, day, retentionDays);
            pending.Clear();
            StorageError = false;
        }
        catch (Exception e) when (e is SqliteException or IOException or InvalidDataException
                                  or UnauthorizedAccessException or FormatException or OverflowException)
        {
            history?.Dispose();
            history = null;
            // Never replay an overlapping session after the original writer exits.
            if (lease == null) sessionOnly = true;
            StorageError = true;
        }
        finally { elapsed.Restart(); }
    }

    public void Dispose()
    {
        history?.Dispose();
        lease?.Dispose();
    }
}
