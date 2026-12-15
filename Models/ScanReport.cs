using System.Text.Json.Serialization;

namespace NetSentinel.Models;

public sealed class ScanReport
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string TargetInput { get; set; } = string.Empty;
    public ScanMode Mode { get; set; } = ScanMode.Auto;
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset CompletedAt { get; set; }
    public long DurationMs { get; set; }
    public int TotalTargets { get; set; }
    public bool Cancelled { get; set; }
    public List<HostResult> Results { get; set; } = new();

    [JsonIgnore]
    public int AliveCount => Results.Count(r => r.Status == HostStatus.Alive);

    [JsonIgnore]
    public int OfflineCount => Results.Count(r => r.Status == HostStatus.Offline);

    [JsonIgnore]
    public int ErrorCount => Results.Count(r => r.Status == HostStatus.Error);

    [JsonIgnore]
    public int SkippedCount => Results.Count(r => r.Status == HostStatus.Skipped);

    [JsonIgnore]
    public int CompletedCount => Results.Count;

    [JsonIgnore]
    public string ModeDisplay => Mode.ToDisplayName();

    [JsonIgnore]
    public string DurationDisplay => DurationMs < 1000 ? $"{DurationMs} ms" : $"{DurationMs / 1000.0:0.0} s";
}
