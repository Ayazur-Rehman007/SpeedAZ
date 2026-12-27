using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SpeedAZ.Core;

namespace SpeedAZ.Network;

[SupportedOSPlatform("windows")]
public static class WindowsRoutes
{
    // Destination lookups only. No packets are sent to these documentation addresses.
    private static readonly IPAddress[] Destinations =
        [IPAddress.Parse("192.0.2.1"), IPAddress.Parse("2001:db8::1")];

    public static Route[] Resolve(Adapter[] adapters)
    {
        var routes = new List<Route>();
        foreach (var destination in Destinations)
        {
            bool v6 = destination.AddressFamily == AddressFamily.InterNetworkV6;
            var address = new byte[28];
            BitConverter.GetBytes((ushort)destination.AddressFamily).CopyTo(address, 0);
            destination.GetAddressBytes().CopyTo(address, v6 ? 8 : 4);
            var row = new byte[104];
            if (GetBestRoute2(IntPtr.Zero, 0, IntPtr.Zero, address, 0, row, new byte[28]) != 0)
                continue;

            // MIB_IPFORWARD_ROW2: LUID at 0, prefix length at 12+28, NextHop at 44.
            // Accept a default or a split-default VPN route, never a narrow host route.
            if (row[40] > 1) continue;
            ulong luid = BitConverter.ToUInt64(row);
            if (ConvertInterfaceLuidToGuid(ref luid, out var id) != 0) continue;
            var adapter = adapters.FirstOrDefault(a => a.Id == id);
            if (adapter == null) continue;
            var hop = v6 ? new IPAddress(row.AsSpan(52, 16), BitConverter.ToUInt32(row, 68))
                         : new IPAddress(row.AsSpan(48, 4));
            if (hop.IsIPv6LinkLocal && hop.ScopeId == 0) hop.ScopeId = BitConverter.ToUInt32(row, 8);
            string? gateway = hop.Equals(IPAddress.Any) || hop.Equals(IPAddress.IPv6Any) ? null : hop.ToString();
            routes.Add(new(id, adapter.Kind, v6, gateway));
        }
        return routes.ToArray();
    }

    [DllImport("iphlpapi.dll")]
    private static extern uint GetBestRoute2(IntPtr luid, uint index, IntPtr source, byte[] destination,
        uint options, [Out] byte[] route, [Out] byte[] bestSource);

    [DllImport("iphlpapi.dll")]
    private static extern uint ConvertInterfaceLuidToGuid(ref ulong luid, out Guid id);
}

public static class LatencyProbe
{
    public static async Task<Probe> SendAsync(string destination, int timeout, CancellationToken token)
    {
        using var ping = new Ping();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(timeout);
        try
        {
            var result = await ping.SendPingAsync(destination, TimeSpan.FromMilliseconds(timeout),
                cancellationToken: limit.Token).ConfigureAwait(false);
            return result.Status switch
            {
                IPStatus.Success => new(ProbeState.Reply, result.RoundtripTime),
                IPStatus.TimedOut => new(ProbeState.Timeout),
                _ => new(ProbeState.Unavailable)
            };
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return new(ProbeState.Timeout); }
        catch (Exception e) when (e is PingException or SocketException or ArgumentException or InvalidOperationException)
        {
            return new(ProbeState.Unavailable);
        }
    }
}
