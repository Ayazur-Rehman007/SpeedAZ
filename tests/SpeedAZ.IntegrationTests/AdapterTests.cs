using System.Net.NetworkInformation;
using SpeedAZ.Network;

namespace SpeedAZ.IntegrationTests;

public class AdapterTests
{
    [Fact]
    public void WindowsCountersAgreeWithBracketingManagedReads()
    {
        if (!OperatingSystem.IsWindows()) return;
        var adapters = Adapter.List();
        Assert.NotEmpty(adapters);
        var adapter = adapters[0];
        var id = adapter.Id;
        var nic = NetworkInterface.GetAllNetworkInterfaces().Single(n => n.Id.Equals(
            id.ToString("B"), StringComparison.OrdinalIgnoreCase));
        var before = nic.GetIPStatistics();
        var sample = adapter.Read();
        var after = nic.GetIPStatistics();
        Assert.True(sample.HasValue);
        Assert.InRange(sample.Value.Received, (ulong)before.BytesReceived, (ulong)after.BytesReceived);
        Assert.InRange(sample.Value.Sent, (ulong)before.BytesSent, (ulong)after.BytesSent);
    }
}
