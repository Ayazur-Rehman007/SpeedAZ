using SpeedAZ.Core;

namespace SpeedAZ.UnitTests;

public class RateMeterTests
{
    private readonly RateMeter meter = new();
    private Rates? Read(ulong received, ulong sent, double time) =>
        meter.Observe(new Counters(received, sent), TimeSpan.FromSeconds(time));

    [Fact]
    public void UsesActualIntervalAndSubtractsBeforeConvertingToDouble()
    {
        Assert.Null(Read(ulong.MaxValue - 6, 100, 1));
        Assert.Equal(new Rates(4, 10), Read(ulong.MaxValue, 115, 2.5));
        Assert.Equal(new Rates(0, 0), Read(ulong.MaxValue, 115, 3));
    }

    [Theory]
    [InlineData(9, 15, 2)]
    [InlineData(15, 9, 2)]
    [InlineData(15, 15, 1)]
    [InlineData(15, 15, 0)]
    [InlineData(15, 15, 7)]
    public void RejectsDiscontinuityAndRebaselines(int rx, int tx, int time)
    {
        Read(10, 10, 1);
        Assert.Null(Read((ulong)rx, (ulong)tx, time));
        Assert.Equal(new Rates(1, 2), Read((ulong)rx + 1, (ulong)tx + 2, time + 1));
    }

    [Fact]
    public void MissingReadBreaksContinuity()
    {
        Read(1, 2, 0);
        Assert.Null(meter.Observe(null, TimeSpan.FromSeconds(1)));
        Assert.Null(Read(5, 7, 2));
    }
}
