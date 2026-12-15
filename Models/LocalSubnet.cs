namespace NetSentinel.Models;

public sealed record LocalSubnet(
    string InterfaceName,
    string InterfaceDescription,
    string LocalAddress,
    uint NetworkAddress,
    int PrefixLength,
    uint Mask)
{
    public string Cidr => $"{NetworkAddressText}/{PrefixLength}";
    public string NetworkAddressText => $"{(NetworkAddress >> 24) & 255}.{(NetworkAddress >> 16) & 255}.{(NetworkAddress >> 8) & 255}.{NetworkAddress & 255}";
    public bool IsPrivate => IsPrivateAddress(NetworkAddress);

    public bool Contains(uint address) => (address & Mask) == NetworkAddress;

    private static bool IsPrivateAddress(uint address)
    {
        var first = (address >> 24) & 255;
        var second = (address >> 16) & 255;
        return first == 10
            || (first == 172 && second is >= 16 and <= 31)
            || (first == 192 && second == 168)
            || (first == 169 && second == 254);
    }
}
