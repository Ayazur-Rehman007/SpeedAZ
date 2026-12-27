using System.Net.NetworkInformation;

namespace SpeedAZ.Core;

public enum AdapterKind { Ethernet, WiFi, Virtual, VpnOrTunnel, Loopback, Other }

public static class Monitoring
{
    public static AdapterKind Classify(NetworkInterfaceType type, string description) => type switch
    {
        NetworkInterfaceType.Loopback => AdapterKind.Loopback,
        NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp => AdapterKind.VpnOrTunnel,
        _ when description.Contains("VPN", StringComparison.OrdinalIgnoreCase) ||
               description.Contains("WireGuard", StringComparison.OrdinalIgnoreCase) ||
               description.Contains("Wintun", StringComparison.OrdinalIgnoreCase) => AdapterKind.VpnOrTunnel,
        _ when description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) ||
               description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase) => AdapterKind.Virtual,
        NetworkInterfaceType.Wireless80211 => AdapterKind.WiFi,
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet => AdapterKind.Ethernet,
        _ => AdapterKind.Other
    };

    public static async Task RunAsync(TimeSpan interval, Func<CancellationToken, Task> poll,
        CancellationToken token)
    {
        if (interval.TotalMilliseconds is < 250 or > 4000)
            throw new ArgumentOutOfRangeException(nameof(interval));

        using var timer = new PeriodicTimer(interval);
        do
        {
            token.ThrowIfCancellationRequested();
            await poll(token).ConfigureAwait(false);
        } while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false));
    }
}

public readonly record struct Usage(decimal Download, decimal Upload)
{
    public decimal Total => Download + Upload;
    public Usage Add(Counters delta) => new(Download + delta.Received, Upload + delta.Sent);
}

public static class Units
{
    public static double Mbps(double bytesPerSecond) => bytesPerSecond * 8 / 1_000_000;
    public static decimal MB(decimal bytes) => bytes / 1_000_000m;
    public static decimal GB(decimal bytes) => bytes / 1_000_000_000m;
    public static double MiB(double bytes) => bytes / 1_048_576;
}
