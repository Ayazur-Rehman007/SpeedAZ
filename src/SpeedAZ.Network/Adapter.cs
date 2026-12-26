using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SpeedAZ.Core;

namespace SpeedAZ.Network;

[SupportedOSPlatform("windows")]
public sealed record Adapter(string Name, Guid Id, AdapterKind Kind = AdapterKind.Other)
{
    public string Label => $"{Name} · {Kind}";

    public static Adapter[] List() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                    n.OperationalStatus == OperationalStatus.Up && Guid.TryParse(n.Id, out _))
        .Select(n => new Adapter(n.Name, Guid.Parse(n.Id), Monitoring.Classify(n.NetworkInterfaceType, n.Description)))
        .OrderBy(n => n.Name).ToArray();

    public Counters? Read()
    {
        Guid id = Id;
        uint error = ConvertInterfaceGuidToLuid(ref id, out ulong luid);
        if (error != 0) throw new Win32Exception((int)error);
        var row = new InterfaceRow { Luid = luid };
        error = GetIfEntry2(ref row);
        if (error != 0) throw new Win32Exception((int)error);
        return row.Status == OperationalStatus.Up ? new Counters(row.InOctets, row.OutOctets) : null;
    }

    [DllImport("iphlpapi.dll")]
    private static extern uint ConvertInterfaceGuidToLuid(ref Guid guid, out ulong luid);

    [DllImport("iphlpapi.dll")]
    private static extern uint GetIfEntry2(ref InterfaceRow row);
}
