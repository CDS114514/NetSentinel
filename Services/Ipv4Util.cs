using System.Globalization;
using System.Net;

namespace NetSentinel.Services;

public static class Ipv4Util
{
    public static bool TryParseExact(string? text, out uint value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('.');
        if (parts.Length != 4)
        {
            return false;
        }

        var bytes = new byte[4];
        for (var i = 0; i < 4; i++)
        {
            if (parts[i].Length == 0 || parts[i].Length > 3)
            {
                return false;
            }

            if (!byte.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out bytes[i]))
            {
                return false;
            }
        }

        value = ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
        return true;
    }

    public static bool TryParseAddress(string? text, out IPAddress address)
    {
        if (TryParseExact(text, out var value))
        {
            address = FromUInt32(value);
            return true;
        }

        address = IPAddress.None;
        return false;
    }

    public static uint ToUInt32(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        if (bytes.Length != 4)
        {
            throw new ArgumentException("Only IPv4 addresses are supported.", nameof(address));
        }

        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }

    public static IPAddress FromUInt32(uint value) => new(new[]
    {
        (byte)(value >> 24),
        (byte)(value >> 16),
        (byte)(value >> 8),
        (byte)value
    });

    public static string ToText(uint value)
    {
        var address = FromUInt32(value);
        return address.ToString();
    }

    public static uint PrefixToMask(int prefixLength)
        => prefixLength <= 0 ? 0u : 0xFFFFFFFFu << (32 - prefixLength);

    public static int MaskToPrefix(uint mask)
    {
        var count = 0;
        while (mask != 0)
        {
            count += (int)(mask & 1);
            mask >>= 1;
        }

        return count;
    }
}
