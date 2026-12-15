using System.Text.Json.Serialization;

namespace NetSentinel.Models;

public sealed class HistoryEntry
{
    public string Id { get; set; } = string.Empty;
    public string TargetInput { get; set; } = string.Empty;
    public ScanMode Mode { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public long DurationMs { get; set; }
    public int TotalTargets { get; set; }
    public int AliveCount { get; set; }
    public int OfflineCount { get; set; }
    public int ErrorCount { get; set; }
    public int SkippedCount { get; set; }
    public bool Cancelled { get; set; }
    public List<HostResult> AliveHosts { get; set; } = new();

    [JsonIgnore]
    public string DateDisplay => StartedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    [JsonIgnore]
    public string ShortDateDisplay => StartedAt.ToLocalTime().ToString("MM-dd HH:mm");

    [JsonIgnore]
    public string ModeDisplay => Mode.ToShortName();

    [JsonIgnore]
    public string DurationDisplay => DurationMs < 1000 ? $"{DurationMs} ms" : $"{DurationMs / 1000.0:0.0} s";

    [JsonIgnore]
    public string StatusDisplay => Cancelled ? "已取消" : "已完成";

    [JsonIgnore]
    public string AliveSummary => $"{AliveCount} / {TotalTargets}";

    [JsonIgnore]
    public string TargetSummary
    {
        get
        {
            var compact = TargetInput.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            while (compact.Contains("  ", StringComparison.Ordinal))
            {
                compact = compact.Replace("  ", " ", StringComparison.Ordinal);
            }

            compact = compact.Trim();
            return compact.Length <= 44 ? compact : $"{compact[..43]}…";
        }
    }

    public static HistoryEntry FromReport(ScanReport report) => new()
    {
        Id = report.Id,
        TargetInput = report.TargetInput,
        Mode = report.Mode,
        StartedAt = report.StartedAt,
        DurationMs = report.DurationMs,
        TotalTargets = report.TotalTargets,
        AliveCount = report.AliveCount,
        OfflineCount = report.OfflineCount,
        ErrorCount = report.ErrorCount,
        SkippedCount = report.SkippedCount,
        Cancelled = report.Cancelled,
        AliveHosts = report.Results.Where(r => r.Status == HostStatus.Alive).ToList()
    };
}
