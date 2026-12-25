using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Turns a client address into a keyed hash, so flags from one network can be recognised without
/// storing the address (spec 0015). It needs a secret key: a plain hash of an IPv4 address can be
/// reversed by trying them all.
/// </summary>
public class NetworkHasher(IConfiguration configuration)
{
    public const string KeySetting = "NETWORK_HASH_KEY";

    private readonly byte[] _key = Encoding.UTF8.GetBytes(
        configuration[KeySetting] is { Length: > 0 } key ? key : "development-only");

    public string? Hash(IPAddress? address)
    {
        if (address is null) return null;
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();

        var bytes = address.GetAddressBytes();
        // One home or phone usually has a whole IPv6 /64, so the rest of the address says nothing.
        if (address.AddressFamily == AddressFamily.InterNetworkV6) bytes = bytes[..8];
        return Convert.ToHexStringLower(HMACSHA256.HashData(_key, bytes));
    }
}
