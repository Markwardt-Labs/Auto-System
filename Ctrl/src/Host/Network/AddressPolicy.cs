namespace Markwardt.ControlScript;

/// <summary>
/// Decides which network addresses a script may connect to without <c>allowLocal</c>.
/// </summary>
internal interface IAddressPolicy
{
    /// <summary>
    /// Tells whether an address is public: not loopback, link-local, private, unspecified or multicast.
    /// </summary>
    /// <param name="address">The resolved address.</param>
    /// <returns>Whether connecting is allowed.</returns>
    bool IsPublic(IPAddress address);
}

/// <summary>
/// The default policy, which also unwraps IPv4 addresses mapped into IPv6.
/// </summary>
internal sealed class AddressPolicy : IAddressPolicy
{
    /// <inheritdoc />
    public bool IsPublic(IPAddress address)
    {
        IPAddress plain = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        if (IPAddress.IsLoopback(plain) || plain.Equals(IPAddress.Any) || plain.Equals(IPAddress.IPv6Any) || plain.IsIPv6LinkLocal || plain.IsIPv6SiteLocal || plain.IsIPv6Multicast)
        {
            return false;
        }

        byte[] bytes = plain.GetAddressBytes();
        if (bytes.Length == 4)
        {
            return !(bytes[0] == 10
                || bytes[0] == 0
                || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
                || (bytes[0] == 192 && bytes[1] == 168)
                || (bytes[0] == 169 && bytes[1] == 254)
                || (bytes[0] == 100 && bytes[1] is >= 64 and <= 127)
                || bytes[0] >= 224);
        }

        return (bytes[0] & 0xFE) != 0xFC;
    }
}
