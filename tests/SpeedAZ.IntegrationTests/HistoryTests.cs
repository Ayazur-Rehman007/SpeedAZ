using Microsoft.Data.Sqlite;
using SpeedAZ.Core;
using SpeedAZ.Data;

namespace SpeedAZ.IntegrationTests;

public sealed class HistoryTests : IDisposable
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");
    private readonly DateOnly day = new(2026, 2, 3);
    private readonly Guid session = Guid.NewGuid();

    [Fact]
    public void RestartAndReplayedWritesNeverDuplicateBytes()
    {
        var first = new Snapshot(session, day, 1, new(10, 1));
        var second = new Snapshot(session, day, 2, new(ulong.MaxValue, 3));
        using (var db = new History(path))
        {
            Assert.Null(db.Read(day, Period.Day));
            db.Save([first, second, second, first], day, 30);
        }
        using var reopened = new History(path);
        reopened.Save([second, first with { Session = Guid.NewGuid() }], day, 30);
        Assert.Equal(new Usage(ulong.MaxValue + 10m, 4), reopened.Read(day, Period.Day));
    }

    [Fact]
    public void CalendarPeriodsAndRetentionUseInclusiveLocalDates()
    {
        using var db = new History(path);
        db.Save(Enumerable.Range(0, 4).Select(i =>
            new Snapshot(session, day.AddDays(-i), i + 1, new(1, 2))), day, 90);
        Assert.Equal(new Usage(1, 2), db.Read(day, Period.Day));
        Assert.Equal(new Usage(2, 4), db.Read(day, Period.Week));
        Assert.Equal(new Usage(3, 6), db.Read(day, Period.Month));
        db.Save([], day, 2);
        Assert.Equal(new Usage(2, 4), db.Read(day, Period.Month));
        Assert.Null(db.Read(day.AddDays(-2), Period.Day));
    }

    [Fact]
    public void FailedBatchRollsBackRetentionAndWrites()
    {
        using var db = new History(path);
        db.Save([new(session, day, 1, new(10, 20))], day, 10);
        IEnumerable<Snapshot> Interrupted()
        {
            yield return new(session, day.AddDays(1), 2, new(1, 2));
            throw new IOException();
        }
        Assert.Throws<IOException>(() => db.Save(Interrupted(), day.AddDays(1), 1));
        Assert.Equal(new Usage(10, 20), db.Read(day, Period.Day));
        Assert.Null(db.Read(day.AddDays(1), Period.Day));
    }

    [Fact]
    public void MigratesEmptyDatabaseAndRejectsUnknownSchema()
    {
        using (new History(path)) { }
        using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version";
            Assert.Equal(1L, command.ExecuteScalar());
            command.CommandText = "PRAGMA user_version=99";
            command.ExecuteNonQuery();
        }
        Assert.Throws<InvalidDataException>(() => new History(path));
    }

    public void Dispose() => File.Delete(path);
}
