using System.Net.NetworkInformation;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: InternalsVisibleTo("SpeedAZ.IntegrationTests")]

namespace SpeedAZ.Network;

// netioapi.h MIB_IF_ROW2. GetIfEntry2 writes the entire row, including OutQLen.
// Inline arrays keep WCHARs and physical addresses in the native buffer.
[StructLayout(LayoutKind.Sequential, Pack = 8)]
internal struct InterfaceRow
{
    [InlineArray(257)]
    internal struct InterfaceString { private ushort first; }

    [InlineArray(32)]
    internal struct PhysicalAddressBytes { private byte first; }

    public ulong Luid;
    public uint InterfaceIndex;
    public Guid InterfaceGuid;
    public InterfaceString Alias, Description;
    public uint PhysicalAddressLength;
    public PhysicalAddressBytes PhysicalAddress, PermanentPhysicalAddress;
    public uint Mtu, Type, TunnelType, MediaType, PhysicalMediumType, AccessType, DirectionType;
    public byte InterfaceAndOperStatusFlags;
    public OperationalStatus Status;
    public uint AdminStatus, MediaConnectState;
    public Guid NetworkGuid;
    public uint ConnectionType;
    public ulong TransmitLinkSpeed, ReceiveLinkSpeed;
    public ulong InOctets, InUcastPkts, InNUcastPkts, InDiscards, InErrors, InUnknownProtos;
    public ulong InUcastOctets, InMulticastOctets, InBroadcastOctets;
    public ulong OutOctets, OutUcastPkts, OutNUcastPkts, OutDiscards, OutErrors;
    public ulong OutUcastOctets, OutMulticastOctets, OutBroadcastOctets, OutQLen;
}
