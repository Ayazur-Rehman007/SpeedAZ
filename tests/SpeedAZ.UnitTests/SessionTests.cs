using SpeedAZ.Core;

namespace SpeedAZ.UnitTests;

public class SessionTests
{
    [Fact]
    public void CountsOnlyDistinctValidIntervalsAcrossMidnight()
    {
        var session = new Session();
        var day = new DateOnly(2026, 12, 31);
        Assert.False(session.Record(1, day, new(Quality.Gap)));
        Assert.Null(session.Total);
        var reading = new Reading(Quality.Live, new(10, 12));
        Assert.True(session.Record(2, day, reading));
        Assert.False(session.Record(2, day, reading));
        Assert.True(session.Record(3, day.AddDays(1), reading));
        Assert.False(session.Record(1, day, reading));
        Assert.Equal(new Usage(10, 12), session.On(day));
        Assert.Equal(new Usage(20, 24), session.Total);
        Assert.Null(new Session().Total);
    }
}
