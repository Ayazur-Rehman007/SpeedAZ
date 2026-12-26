using System.Net.NetworkInformation;
using SpeedAZ.Core;

namespace SpeedAZ.UnitTests;

public class MonitoringTests
{
    [Fact]
    public void BreaksContinuityOnDisconnectSwitchResetAndStall()
    {
        var meter = new RateMeter();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Reading Read(Guid id, ulong? bytes, int seconds) =>
            meter.Measure(id, bytes.HasValue ? new Counters(bytes.Value, 0) : null, TimeSpan.FromSeconds(seconds));

        Assert.Equal(Quality.Baseline, Read(a, 100, 0).State);
        Assert.Equal(Quality.Disconnected, Read(a, null, 1).State);
        Assert.Equal(Quality.Baseline, Read(a, 300, 2).State);
        Assert.Equal(Quality.Switched, Read(b, 900, 3).State);
        Assert.Equal(Quality.Reset, Read(b, 10, 4).State);
        Assert.Equal(Quality.Gap, Read(b, 50, 10).State);
        Assert.Equal(Quality.InvalidTime, Read(b, 60, 10).State);
        Assert.Equal(new Counters(12, 0), Read(b, 72, 11).Delta);
    }

    [Theory]
    [InlineData(NetworkInterfaceType.Wireless80211, "", AdapterKind.WiFi)]
    [InlineData(NetworkInterfaceType.Ethernet, "", AdapterKind.Ethernet)]
    [InlineData(NetworkInterfaceType.Ethernet, "Hyper-V", AdapterKind.Virtual)]
    [InlineData(NetworkInterfaceType.Ethernet, "WireGuard", AdapterKind.VpnOrTunnel)]
    [InlineData(NetworkInterfaceType.Loopback, "", AdapterKind.Loopback)]
    public void ClassifiesAdapters(NetworkInterfaceType type, string name, AdapterKind expected) =>
        Assert.Equal(expected, Monitoring.Classify(type, name));

    [Fact]
    public void DistinguishesDecimalAndBinaryUnits()
    {
        Assert.Equal(8, Units.Mbps(1_000_000));
        Assert.Equal(1, Units.MiB(1_048_576));
        Assert.Equal(1.048576m, Units.MB(1_048_576));
        Assert.Equal(1m, Units.GB(1_000_000_000));
        Assert.Equal(2m * ulong.MaxValue, new Usage().Add(new(ulong.MaxValue, ulong.MaxValue)).Total);
    }

    [Fact]
    public async Task CancellationStopsPollingAndCompletesCleanup()
    {
        using var stop = new CancellationTokenSource();
        int calls = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Monitoring.RunAsync(TimeSpan.FromSeconds(1), _ =>
            {
                calls++;
                stop.Cancel();
                return Task.CompletedTask;
            }, stop.Token));
        Assert.Equal(1, calls);
    }
}
