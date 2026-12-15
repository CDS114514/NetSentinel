using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using NetSentinel.Models;

namespace NetSentinel.Services;

public sealed class TargetParseResult
{
    public List<ScanTarget> Targets { get; init; } = new();
    public List<string> Warnings { get; init; } = new();
}

public static class TargetParser
{
    public const int DefaultMaxTargets = 4096;
    public const int MaxTcpPorts = 32;

    private static readonly char[] Separators =
    {
        ' ', '\t', '\r', '\n', ',', ';', '，', '；', '、'
    };

    public static async Task<TargetParseResult> ParseAsync(
        string? input,
        int maxTargets = DefaultMaxTargets,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new UserInputException("请输入至少一个目标，例如 192.168.1.0/24 或 192.168.1.1-20。");
        }

        var tokens = input.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            throw new UserInputException("未找到有效的扫描目标。");
        }

        var targets = new List<ScanTarget>();
        var warnings = new List<string>();
        var seen = new HashSet<uint>();
        var duplicateCount = 0;

        void Add(uint address, string? assignedName = null)
        {
            if (!seen.Add(address))
            {
                duplicateCount++;
                return;
            }

            if (targets.Count >= maxTargets)
            {
                throw new UserInputException($"目标数量超过单次上限 {maxTargets} 台，请拆分后分批扫描。");
            }

            targets.Add(new ScanTarget(Ipv4Util.ToText(address), assignedName));
        }

        foreach (var rawToken in tokens)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var token = rawToken.Trim().Trim('[', ']');
            if (token.Length == 0)
            {
                continue;
            }

            if (token.Contains('/', StringComparison.Ordinal))
            {
                ParseCidr(token, maxTargets, Add);
                continue;
            }

            if (token.Contains('*', StringComparison.Ordinal))
            {
                ParseWildcard(token, maxTargets, Add);
                continue;
            }

            if (TryParseRange(token, out var rangeStart, out var rangeEnd))
            {
                if (rangeStart > rangeEnd)
                {
                    throw new UserInputException($"地址范围起止顺序有误：「{token}」。");
                }

                var count = (ulong)(rangeEnd - rangeStart) + 1;
                if (count > (ulong)maxTargets)
                {
                    throw new UserInputException($"地址范围「{token}」包含 {count} 台主机，超过单次上限 {maxTargets}。");
                }

                for (var current = rangeStart; current <= rangeEnd; current++)
                {
                    Add(current);
                    if (current == uint.MaxValue)
                    {
                        break;
                    }
                }

                continue;
            }

            if (Ipv4Util.TryParseExact(token, out var single))
            {
                Add(single);
                continue;
            }

            if (token.Contains(':', StringComparison.Ordinal))
            {
                throw new UserInputException($"「{token}」不是受支持的 IPv4 目标。本系统暂不支持 IPv6，请输入 IPv4 地址、CIDR、范围或主机名。");
            }

            await ResolveHostNameAsync(token, (target, _) => Add(target, token), cancellationToken).ConfigureAwait(false);
        }

        if (targets.Count == 0)
        {
            throw new UserInputException("未找到有效的 IPv4 扫描目标，请检查输入内容。");
        }

        if (duplicateCount > 0)
        {
            warnings.Add($"已自动去重 {duplicateCount} 个重复地址。");
        }

        return new TargetParseResult
        {
            Targets = targets,
            Warnings = warnings
        };
    }

    private static void ParseCidr(string token, int maxTargets, Action<uint, string?> add)
    {
        var pieces = token.Split('/');
        if (pieces.Length != 2
            || !Ipv4Util.TryParseExact(pieces[0], out _)
            || !int.TryParse(pieces[1], out var prefix)
            || prefix is < 0 or > 32)
        {
            throw new UserInputException($"CIDR 格式无效：「{token}」。示例：192.168.1.0/24。");
        }

        Ipv4Util.TryParseExact(pieces[0], out var address);
        var mask = Ipv4Util.PrefixToMask(prefix);
        var network = address & mask;
        var broadcast = network | ~mask;
        var total = 1UL << (32 - prefix);
        var usable = prefix <= 30 ? total - 2 : total;
        if (usable > (ulong)maxTargets)
        {
            throw new UserInputException($"CIDR「{token}」包含 {usable} 台可扫描主机，超过单次上限 {maxTargets}，请拆分为更小的网段。");
        }

        var first = prefix <= 30 ? network + 1 : network;
        var last = prefix <= 30 ? broadcast - 1 : broadcast;
        for (var current = first; current <= last; current++)
        {
            add(current, null);
            if (current == uint.MaxValue)
            {
                break;
            }
        }
    }

    private static void ParseWildcard(string token, int maxTargets, Action<uint, string?> add)
    {
        var pieces = token.Split('.');
        if (pieces.Length != 4 || pieces[3] != "*")
        {
            throw new UserInputException($"通配符格式无效：「{token}」。目前仅支持 192.168.1.* 这样以最后一节通配的形式。");
        }

        var octets = new byte[3];
        for (var i = 0; i < 3; i++)
        {
            if (!byte.TryParse(pieces[i], out octets[i]))
            {
                throw new UserInputException($"通配符格式无效：「{token}」。");
            }
        }

        if (maxTargets < 254)
        {
            throw new UserInputException("单次目标上限过小，无法展开通配符地址。");
        }

        var prefix = ((uint)octets[0] << 24) | ((uint)octets[1] << 16) | ((uint)octets[2] << 8);
        for (var host = 1; host <= 254; host++)
        {
            add(prefix | (uint)host, null);
        }
    }

    private static bool TryParseRange(string token, out uint start, out uint end)
    {
        start = end = 0;
        var dash = token.IndexOf('-');
        if (dash <= 0 || dash != token.LastIndexOf('-'))
        {
            return false;
        }

        var left = token[..dash];
        var right = token[(dash + 1)..];
        if (!Ipv4Util.TryParseExact(left, out start))
        {
            return false;
        }

        if (Ipv4Util.TryParseExact(right, out end))
        {
            return true;
        }

        if (byte.TryParse(right, out var lastOctet))
        {
            var baseAddress = start & 0xFFFFFF00u;
            end = baseAddress | lastOctet;
            return true;
        }

        return false;
    }

    private static async Task ResolveHostNameAsync(string hostName, Action<uint, string?> add, CancellationToken cancellationToken)
    {
        if (!Regex.IsMatch(hostName, @"^[A-Za-z0-9](?:[A-Za-z0-9\-\.]{0,251}[A-Za-z0-9])?$"))
        {
            throw new UserInputException($"无法识别目标「{hostName}」。请输入 IPv4 地址、CIDR、地址范围或主机名。");
        }

        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(hostName, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is SocketException or ArgumentException)
        {
            throw new UserInputException($"无法解析主机名「{hostName}」，请检查 DNS 或直接输入 IPv4 地址。");
        }

        var ipv4 = addresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToList();
        if (ipv4.Count == 0)
        {
            throw new UserInputException($"主机名「{hostName}」没有解析到 IPv4 地址。");
        }

        foreach (var address in ipv4)
        {
            add(Ipv4Util.ToUInt32(address), hostName);
        }
    }

    public static List<int> ParsePorts(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new UserInputException("请输入至少一个 TCP 端口，例如 80, 443, 22。");
        }

        var result = new SortedSet<int>();
        var tokens = input.Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var token in tokens)
        {
            if (token.Contains('-', StringComparison.Ordinal))
            {
                var parts = token.Split('-');
                if (parts.Length != 2 || !int.TryParse(parts[0], out var from) || !int.TryParse(parts[1], out var to)
                    || from < 1 || to > 65535 || from > to)
                {
                    throw new UserInputException($"端口范围无效：「{token}」。端口范围为 1-65535。");
                }

                for (var port = from; port <= to; port++)
                {
                    result.Add(port);
                    if (result.Count > MaxTcpPorts)
                    {
                        throw new UserInputException($"端口数量超过 {MaxTcpPorts} 个，请精简后再扫描。");
                    }
                }
            }
            else
            {
                if (!int.TryParse(token, out var port) || port is < 1 or > 65535)
                {
                    throw new UserInputException($"端口「{token}」无效。端口范围为 1-65535。");
                }

                result.Add(port);
                if (result.Count > MaxTcpPorts)
                {
                    throw new UserInputException($"端口数量超过 {MaxTcpPorts} 个，请精简后再扫描。");
                }
            }
        }

        if (result.Count == 0)
        {
            throw new UserInputException("请输入至少一个 TCP 端口。");
        }

        return result.ToList();
    }
}
