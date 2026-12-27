using System.Net;
using System.Net.Sockets;

/// <summary>What counts as one client network, for rate limits and flags (specs 0015, 0016).</summary>
public static class ClientNetwork
{
    /// <summary>
    /// The bytes that identify the network. One home or phone usually has a whole IPv6 /64, so the
    /// rest of an IPv6 address says nothing.
    /// </summary>
    public static byte[] Bytes(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        var bytes = address.GetAddressBytes();
        return address.AddressFamily == AddressFamily.InterNetworkV6 ? bytes[..8] : bytes;
    }

    public static string Key(IPAddress? address) => address is null ? "unknown" : Convert.ToHexString(Bytes(address));
}
