using SpeedAZ.Core;
using SpeedAZ.Data;

namespace SpeedAZ.IntegrationTests;

public sealed class RecorderTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory().FullName;
    private readonly DateOnly day = new(2026, 12, 26);
    private readonly Reading sample = new(Quality.Live, new(100, 50));

    [Fact]
    public void ShutdownFlushAndRestartAccumulateWithoutBridgingOfflineTime()
    {
        using (var first = new UsageRecorder(directory, 90))
        {
            first.Observe(1, day, new(Quality.Baseline));
            Assert.Null(first.Today);
            first.Observe(2, day, sample);
            first.Observe(2, day, sample);
            first.Flush(day);
            Assert.False(first.StorageError);
        }

        using var second = new UsageRecorder(directory, 90);
        second.Observe(1, day, new(Quality.Baseline));
        Assert.Null(second.SessionTotal);
        Assert.Equal(new Usage(100, 50), second.Today);
        second.Observe(2, day, sample);
        Assert.Equal(new Usage(200, 100), second.Today);
        second.Observe(3, day.AddDays(1), sample);
        Assert.Equal(new Usage(100, 50), second.Today);
        second.Observe(4, day, sample);
        Assert.Equal(new Usage(300, 150), second.Today);
    }

    [Fact]
    public void OverlappingInstanceCannotPersistDuplicateTraffic()
    {
        using var second = new UsageRecorder(directory, 90);
        using (var first = new UsageRecorder(directory, 90))
        {
            first.Observe(1, day, sample);
            second.Observe(1, day, sample);
            Assert.True(second.StorageError);
            Assert.Null(second.Today);
            Assert.Equal(new Usage(100, 50), second.SessionTotal);
        }
        second.Flush(day);
        using var next = new UsageRecorder(directory, 90);
        next.Observe(1, day, new(Quality.Baseline));
        Assert.Equal(new Usage(100, 50), next.Today);
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
