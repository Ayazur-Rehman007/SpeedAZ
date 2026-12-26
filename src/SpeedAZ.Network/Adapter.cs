using System.ComponentModel;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SpeedAZ.Core;

namespace SpeedAZ.Network;

[SupportedOSPlatform("windows")]
public sealed record Adapter(string Name, Guid Id)
{
    public static Adapter[] List() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                    n.OperationalStatus == OperationalStatus.Up && Guid.TryParse(n.Id, out _))
        .Select(n => new Adapter(n.Name, Guid.Parse(n.Id)))
        .OrderBy(n => n.Name).ToArray();

    public Counters? Read()
    {
        Guid id = Id;
        uint error = ConvertInterfaceGuidToLuid(ref id, out ulong luid);
        if (error != 0) throw new Win32Exception((int)error);
        var row = new InterfaceRow { Luid = luid };
        error = GetIfEntry2(ref row);
        if (error != 0) throw new Win32Exception((int)error);
        return row.Status == 1 ? new Counters(row.InOctets, row.OutOctets) : null;
    }

    // Windows SDK netioapi.h MIB_IF_ROW2, default 8-byte packing.
    // Reserve the complete native buffer including the unused trailing counters.
    [StructLayout(LayoutKind.Explicit, Size = 1344)]
    private struct InterfaceRow
    {
        [FieldOffset(0)] public ulong Luid;
        [FieldOffset(1148)] public uint Status;
        [FieldOffset(1200)] public ulong InOctets;
        [FieldOffset(1272)] public ulong OutOctets;
    }

    [DllImport("iphlpapi.dll")]
    private static extern uint ConvertInterfaceGuidToLuid(ref Guid guid, out ulong luid);

    [DllImport("iphlpapi.dll")]
    private static extern uint GetIfEntry2(ref InterfaceRow row);
}
