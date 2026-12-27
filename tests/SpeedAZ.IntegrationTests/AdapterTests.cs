using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Net.NetworkInformation;
using SpeedAZ.Network;

namespace SpeedAZ.IntegrationTests;

public class AdapterTests
{
    [Fact]
    public void InterfaceRowMatchesWindowsSdkLayout()
    {
        Assert.Equal(1352, Unsafe.SizeOf<InterfaceRow>());
        Assert.Equal(1352, Marshal.SizeOf<InterfaceRow>());
        Assert.Equal(1156, Marshal.OffsetOf<InterfaceRow>(nameof(InterfaceRow.Status)).ToInt32());
        Assert.Equal(1208, Marshal.OffsetOf<InterfaceRow>(nameof(InterfaceRow.InOctets)).ToInt32());
        Assert.Equal(1280, Marshal.OffsetOf<InterfaceRow>(nameof(InterfaceRow.OutOctets)).ToInt32());
    }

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
