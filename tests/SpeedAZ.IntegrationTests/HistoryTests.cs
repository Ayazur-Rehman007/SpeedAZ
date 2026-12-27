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
    public void DailyRangeCombinesSessionsAndPreservesGapsAndPrecision()
    {
        using var db = new History(path);
        db.Save([new(session, day, 1, new(ulong.MaxValue, 3)),
            new(Guid.NewGuid(), day, 1, new(10, 5)),
            new(session, day.AddDays(-2), 2, new(0, 0)),
            new(session, day.AddDays(-3), 3, new(1, 1))], day, 90);
        var days = History.Daily(path, day.AddDays(-2), day);
        Assert.Equal(2, days.Count);
        Assert.Equal(new Usage(ulong.MaxValue + 10m, 8), days[day]);
        Assert.Equal(new Usage(0, 0), days[day.AddDays(-2)]);
        Assert.Empty(History.Daily(path, day.AddDays(-1), day.AddDays(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => History.Daily(path, day, day.AddDays(-1)));
    }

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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PopulatedDatabaseIsBackedUpAndMigrationFailureRollsBack(bool conflict)
    {
        SqliteConnection Open(string file)
        {
            var db = new SqliteConnection($"Data Source={file};Pooling=False");
            db.Open();
            return db;
        }
        using (var db = Open(path))
        using (var sql = db.CreateCommand())
        {
            sql.CommandText = "CREATE TABLE legacy(value INTEGER); INSERT INTO legacy VALUES(17);" +
                (conflict ? "CREATE TABLE usage(id INTEGER);" : "");
            sql.ExecuteNonQuery();
        }
        if (conflict) Assert.Throws<SqliteException>(() => new History(path));
        else using (new History(path)) { }
        foreach (var file in new[] { path, path + ".before-v1" })
        {
            Assert.True(File.Exists(file));
            using var db = Open(file);
            using var sql = db.CreateCommand();
            sql.CommandText = "SELECT value FROM legacy";
            Assert.Equal(17L, sql.ExecuteScalar());
            sql.CommandText = "PRAGMA user_version";
            Assert.Equal(file == path && !conflict ? 1L : 0L, sql.ExecuteScalar());
        }
    }

    public void Dispose()
    {
        File.Delete(path);
        File.Delete(path + ".before-v1");
    }
}
