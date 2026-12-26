using SpeedAZ.Network;
using SpeedAZ.Core;

namespace SpeedAZ.IntegrationTests;

public class ConnectivityTests
{
    [Fact]
    public void WindowsDefaultRouteBelongsToAnActiveInterface()
    {
        if (!OperatingSystem.IsWindows()) return;
        var adapters = Adapter.List();
        var route = Routing.Choose(WindowsRoutes.Resolve(adapters));
        Assert.NotNull(route);
        var ids = new List<Guid>();
        foreach (var adapter in adapters) ids.Add(adapter.Id);
        Assert.Contains(route.Id, ids);
    }

    [Fact]
    public async Task WindowsLoopbackRespondsToIcmp()
    {
        if (!OperatingSystem.IsWindows()) return;
        var reply = await LatencyProbe.SendAsync("127.0.0.1", 3000, CancellationToken.None);
        Assert.Equal(ProbeState.Reply, reply.State);
        Assert.NotNull(reply.Milliseconds);
    }
}
