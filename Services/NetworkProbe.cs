using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace NetSentinel.Services;

public readonly record struct PingProbeResult(bool Success, int? LatencyMs, int? Ttl, string? Error);
public readonly record struct OpenPortInfo(int Port, int LatencyMs);

public static class NetworkProbe
{
    private static readonly byte[] PingBuffer = Enumerable.Repeat((byte)0x4E, 32).ToArray();

    public static async Task<PingProbeResult> PingAsync(
        IPAddress address,
        int timeoutMs,
        int attempts,
        CancellationToken cancellationToken)
    {
        attempts = Math.Clamp(attempts, 1, 3);
        string? lastError = null;

        using var ping = new Ping();
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var options = new PingOptions(128, true);
                var reply = await ping.SendPingAsync(address, timeoutMs, PingBuffer, options)
                    .WaitAsync(TimeSpan.FromMilliseconds(timeoutMs + 350), cancellationToken)
                    .ConfigureAwait(false);

                if (reply.Status == IPStatus.Success)
                {
                    return new PingProbeResult(
                        true,
                        (int)Math.Max(0, Math.Min(int.MaxValue, reply.RoundtripTime)),
                        reply.Options?.Ttl,
                        null);
                }

                lastError = reply.Status switch
                {
                    IPStatus.TimedOut => null,
                    IPStatus.TtlExpired => "TTL 耗尽",
                    IPStatus.DestinationHostUnreachable => "目标主机不可达",
                    IPStatus.DestinationNetworkUnreachable => "目标网络不可达",
                    IPStatus.DestinationPortUnreachable => "目标端口不可达",
                    _ => $"ICMP 状态：{reply.Status}"
                };
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (TimeoutException)
            {
                lastError = null;
            }
            catch (PingException ex)
            {
                lastError = $"ICMP 不可用：{ex.InnerException?.Message ?? ex.Message}";
            }
            catch (Exception ex)
            {
                lastError = $"ICMP 探测失败：{ex.Message}";
            }

            if (attempt + 1 < attempts)
            {
                try
                {
                    await Task.Delay(100, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
            }
        }

        return new PingProbeResult(false, null, null, lastError);
    }

    public static async Task<List<OpenPortInfo>> GetOpenPortsAsync(
        IPAddress address,
        IReadOnlyList<int> ports,
        int timeoutMs,
        CancellationToken cancellationToken)
    {
        if (ports.Count == 0)
        {
            return new List<OpenPortInfo>();
        }

        var tasks = ports.Distinct().OrderBy(p => p).Select(port => ProbePortAsync(address, port, timeoutMs, cancellationToken)).ToArray();
        var results = await Task.WhenAll(tasks).ConfigureAwait(false);
        return results
            .Where(r => r is not null)
            .Select(r => r!.Value)
            .OrderBy(r => r.Port)
            .ToList();
    }

    private static async Task<OpenPortInfo?> ProbePortAsync(
        IPAddress address,
        int port,
        int timeoutMs,
        CancellationToken cancellationToken)
    {
        using var client = new TcpClient(address.AddressFamily);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeoutMs);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await client.ConnectAsync(address, port, timeoutCts.Token).ConfigureAwait(false);
            stopwatch.Stop();
            return new OpenPortInfo(port, (int)Math.Min(int.MaxValue, stopwatch.ElapsedMilliseconds));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (SocketException)
        {
            return null;
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
    }

    public static async Task<string?> TryResolveHostNameAsync(
        IPAddress address,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        try
        {
            var entry = await Dns.GetHostEntryAsync(address)
                .WaitAsync(timeout, cancellationToken)
                .ConfigureAwait(false);
            var name = entry.HostName?.Trim();
            if (string.IsNullOrWhiteSpace(name) || name == address.ToString())
            {
                return null;
            }

            return name;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static bool TryGetMacAddress(IPAddress address, out string? macAddress, out string? error)
    {
        macAddress = null;
        error = null;

        if (!OperatingSystem.IsWindows())
        {
            error = "ARP 探测仅支持 Windows";
            return false;
        }

        if (address.AddressFamily != AddressFamily.InterNetwork)
        {
            error = "ARP 仅支持 IPv4";
            return false;
        }

        try
        {
            // SendARP expects the address in the same byte order returned by
            // inet_addr. BitConverter.ToUInt32 on little-endian Windows gives
            // that representation (the reverse of our Ipv4Util network value).
            var destination = BitConverter.ToUInt32(address.GetAddressBytes(), 0);
            var mac = new byte[6];
            var length = (uint)mac.Length;
            var result = SendARP(destination, 0, mac, ref length);
            if (result == 0 && length >= 6)
            {
                macAddress = string.Join(":", mac.Take(6).Select(b => b.ToString("X2")));
                return true;
            }

            error = $"ARP 请求失败（错误码 {result}）";
            return false;
        }
        catch (Exception ex)
        {
            error = $"ARP 探测失败：{ex.Message}";
            return false;
        }
    }

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int SendARP(uint destinationIp, uint sourceIp, byte[] physicalAddress, ref uint physicalAddressLength);
}
