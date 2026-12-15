using System.Diagnostics;
using System.Net;
using NetSentinel.Models;

namespace NetSentinel.Services;

public sealed class HostScanner
{
    public async Task<ScanReport> ScanAsync(
        string targetInput,
        IReadOnlyList<ScanTarget> targets,
        ScanOptions options,
        IProgress<ScanNotification>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (targets.Count == 0)
        {
            throw new ArgumentException("At least one target is required.", nameof(targets));
        }

        var timeoutMs = Math.Clamp(options.TimeoutMs, 250, 10_000);
        var concurrency = Math.Clamp(options.Concurrency, 1, 128);
        var retries = Math.Clamp(options.Retries, 1, 3);
        var ports = options.TcpPorts
            .Where(p => p is >= 1 and <= 65535)
            .Distinct()
            .OrderBy(p => p)
            .Take(TargetParser.MaxTcpPorts)
            .ToList();

        var normalizedOptions = new ScanOptions
        {
            Mode = options.Mode,
            TimeoutMs = timeoutMs,
            Concurrency = concurrency,
            Retries = retries,
            ResolveHostNames = options.ResolveHostNames,
            TcpPorts = ports
        };

        var localSubnets = LocalNetwork.GetSubnets();
        var startedAt = DateTimeOffset.Now;
        var stopwatch = Stopwatch.StartNew();
        var results = new HostResult?[targets.Count];
        var completed = 0;
        var alive = 0;
        var offline = 0;
        var errors = 0;
        var skipped = 0;
        var wasCancelled = false;

        try
        {
            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = concurrency,
                CancellationToken = cancellationToken
            };

            await Parallel.ForEachAsync(
                Enumerable.Range(0, targets.Count),
                parallelOptions,
                async (index, token) =>
                {
                    var result = await ProbeAsync(
                        targets[index],
                        normalizedOptions,
                        localSubnets,
                        token).ConfigureAwait(false);

                    results[index] = result;
                    var done = Interlocked.Increment(ref completed);

                    switch (result.Status)
                    {
                        case HostStatus.Alive:
                            Interlocked.Increment(ref alive);
                            break;
                        case HostStatus.Offline:
                            Interlocked.Increment(ref offline);
                            break;
                        case HostStatus.Skipped:
                            Interlocked.Increment(ref skipped);
                            break;
                        default:
                            Interlocked.Increment(ref errors);
                            break;
                    }

                    progress?.Report(new ScanNotification
                    {
                        Host = result,
                        Completed = done,
                        Total = targets.Count,
                        Alive = Volatile.Read(ref alive),
                        Offline = Volatile.Read(ref offline),
                        Errors = Volatile.Read(ref errors),
                        Skipped = Volatile.Read(ref skipped)
                    });
                }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            wasCancelled = true;
        }

        stopwatch.Stop();
        var completedResults = results.Where(r => r is not null).Select(r => r!).ToList();
        var report = new ScanReport
        {
            Id = Guid.NewGuid().ToString("N")[..8],
            TargetInput = targetInput.Trim(),
            Mode = normalizedOptions.Mode,
            StartedAt = startedAt,
            CompletedAt = DateTimeOffset.Now,
            DurationMs = stopwatch.ElapsedMilliseconds,
            TotalTargets = targets.Count,
            Cancelled = wasCancelled,
            Results = completedResults
        };

        return report;
    }

    private static async Task<HostResult> ProbeAsync(
        ScanTarget target,
        ScanOptions options,
        IReadOnlyList<LocalSubnet> localSubnets,
        CancellationToken cancellationToken)
    {
        var address = IPAddress.Parse(target.Address);
        var result = new HostResult
        {
            Address = target.Address,
            HostName = target.AssignedName,
            Status = HostStatus.Offline
        };

        try
        {
            var methods = new List<string>(3);
            var notes = new List<string>(2);
            var local = LocalNetwork.IsLocalAddress(address, localSubnets);

            if (options.Mode is ScanMode.Auto or ScanMode.Arp)
            {
                if (local && OperatingSystem.IsWindows())
                {
                    if (NetworkProbe.TryGetMacAddress(address, out var mac, out var arpError) && mac is not null)
                    {
                        result.MacAddress = mac;
                        methods.Add("ARP");
                    }
                    else if (options.Mode == ScanMode.Arp)
                    {
                        notes.Add(arpError ?? "ARP 请求未获得响应");
                    }
                }
                else if (options.Mode == ScanMode.Arp)
                {
                    result.Status = HostStatus.Skipped;
                    result.Note = !OperatingSystem.IsWindows()
                        ? "ARP 探测仅支持 Windows 操作系统"
                        : "目标不在本机局域网，ARP 探测不适用";
                    return result;
                }
            }

            if (options.Mode is ScanMode.Auto or ScanMode.Icmp)
            {
                var ping = await NetworkProbe.PingAsync(address, options.TimeoutMs, options.Retries, cancellationToken)
                    .ConfigureAwait(false);
                if (ping.Success)
                {
                    methods.Add("ICMP");
                    result.LatencyMs = ping.LatencyMs;
                    result.Ttl = ping.Ttl;
                }
                else if (ping.Error is not null)
                {
                    notes.Add(ping.Error);
                }
            }

            if (options.Mode is ScanMode.Auto or ScanMode.Tcp)
            {
                var openPorts = await NetworkProbe.GetOpenPortsAsync(
                    address,
                    options.TcpPorts,
                    options.TimeoutMs,
                    cancellationToken).ConfigureAwait(false);
                if (openPorts.Count > 0)
                {
                    methods.Add("TCP");
                    result.OpenPorts = openPorts.Select(p => p.Port).ToList();
                    if (result.LatencyMs is null)
                    {
                        result.LatencyMs = openPorts.Min(p => p.LatencyMs);
                    }
                }
            }

            if (methods.Count > 0)
            {
                result.Status = HostStatus.Alive;
                result.DiscoveryMethod = string.Join(" + ", methods);
                result.OsGuess = GuessOs(result.Ttl);
                result.Note = null;

                if (string.IsNullOrWhiteSpace(result.HostName) && options.ResolveHostNames)
                {
                    result.HostName = await NetworkProbe.TryResolveHostNameAsync(
                        address,
                        TimeSpan.FromMilliseconds(Math.Clamp(options.TimeoutMs, 600, 1500)),
                        cancellationToken).ConfigureAwait(false);
                }
            }
            else
            {
                result.Status = HostStatus.Offline;
                result.DiscoveryMethod = null;
                result.OsGuess = null;
                result.Note = notes.Count > 0 ? string.Join("；", notes.Distinct()) : null;
            }

            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            result.Status = HostStatus.Error;
            result.Note = $"探测异常：{ex.Message}";
            return result;
        }
    }

    private static string? GuessOs(int? ttl)
    {
        if (ttl is null)
        {
            return null;
        }

        var initialTtl = ttl.Value <= 64 ? 64 : ttl.Value <= 128 ? 128 : 255;
        return initialTtl switch
        {
            64 => "Linux / Unix 类",
            128 => "Windows 类",
            _ => "网络设备 / 其他"
        };
    }
}
