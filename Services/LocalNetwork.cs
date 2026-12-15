using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using NetSentinel.Models;

namespace NetSentinel.Services;

public static class LocalNetwork
{
    public static IReadOnlyList<LocalSubnet> GetSubnets()
    {
        var result = new List<LocalSubnet>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var interfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up)
                .Where(n => n.NetworkInterfaceType is not NetworkInterfaceType.Loopback and not NetworkInterfaceType.Tunnel)
                .OrderBy(n => InterfaceRank(n.NetworkInterfaceType))
                .ThenByDescending(n => SafeSpeed(n))
                .ToList();

            foreach (var nic in interfaces)
            {
                IPInterfaceProperties properties;
                try
                {
                    properties = nic.GetIPProperties();
                }
                catch (NetworkInformationException)
                {
                    continue;
                }

                foreach (var unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork
                        || IPAddress.IsLoopback(unicast.Address)
                        || unicast.IPv4Mask is null)
                    {
                        continue;
                    }

                    var address = Ipv4Util.ToUInt32(unicast.Address);
                    var mask = Ipv4Util.ToUInt32(unicast.IPv4Mask);
                    if (mask == 0)
                    {
                        continue;
                    }

                    var prefix = Ipv4Util.MaskToPrefix(mask);
                    var network = address & mask;
                    var key = $"{network}/{prefix}";
                    if (!seen.Add(key))
                    {
                        continue;
                    }

                    result.Add(new LocalSubnet(
                        nic.Name,
                        nic.Description,
                        unicast.Address.ToString(),
                        network,
                        prefix,
                        mask));
                }
            }
        }
        catch (NetworkInformationException)
        {
            // No usable network information is fine; the UI falls back to manual input.
        }

        return result
            .OrderByDescending(s => s.IsPrivate)
            .ThenBy(s => s.InterfaceName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static bool IsLocalAddress(IPAddress address, IReadOnlyList<LocalSubnet>? subnets = null)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        var value = Ipv4Util.ToUInt32(address);
        subnets ??= GetSubnets();
        return subnets.Any(s => s.Contains(value));
    }

    public static LocalSubnet? GetPrimarySubnet()
    {
        var subnets = GetSubnets();
        var physical = subnets
            .Where(s => !IsVirtualAdapter(s))
            .ToList();
        return physical.FirstOrDefault(s => IsPrivate(s.LocalAddress))
            ?? physical.FirstOrDefault()
            ?? subnets.FirstOrDefault(s => IsPrivate(s.LocalAddress))
            ?? subnets.FirstOrDefault();
    }

    private static readonly string[] VirtualAdapterMarkers =
    {
        "vmware", "vmnet", "virtual", "vbox", "virtualbox", "hyper-v", "vethernet",
        "loopback", "tap-", "tunnel", "wireguard", "tailscale", "zerotier", "npcap",
        "wsl", "docker", "bluetooth", "pseudo", "vpn"
    };

    private static bool IsVirtualAdapter(LocalSubnet subnet)
    {
        var text = $"{subnet.InterfaceName} {subnet.InterfaceDescription}";
        return VirtualAdapterMarkers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsPrivate(string address) => address.StartsWith("192.168.", StringComparison.Ordinal)
        || address.StartsWith("10.", StringComparison.Ordinal)
        || address.StartsWith("172.", StringComparison.Ordinal)
        || address.StartsWith("169.254.", StringComparison.Ordinal);

    public static string SuggestScanRange(LocalSubnet? subnet)
    {
        if (subnet is null)
        {
            return "192.168.1.0/24";
        }

        // Keep the suggested scan small enough for a quick classroom demo. A
        // large campus /16 is narrowed to the local /24 around this machine.
        if (subnet.PrefixLength >= 20)
        {
            return subnet.Cidr;
        }

        if (Ipv4Util.TryParseExact(subnet.LocalAddress, out var local))
        {
            return $"{Ipv4Util.ToText(local & 0xFFFFFF00u)}/24";
        }

        return subnet.Cidr;
    }

    private static int InterfaceRank(NetworkInterfaceType type) => type switch
    {
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT
            or NetworkInterfaceType.FastEthernetFx => 0,
        NetworkInterfaceType.Wireless80211 => 1,
        NetworkInterfaceType.Ppp => 2,
        NetworkInterfaceType.Tunnel => 6,
        _ => 3
    };

    private static long SafeSpeed(NetworkInterface nic)
    {
        try
        {
            return nic.Speed;
        }
        catch (Exception)
        {
            return 0;
        }
    }
}
