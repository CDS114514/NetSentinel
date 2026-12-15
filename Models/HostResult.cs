using System.Text.Json.Serialization;

namespace NetSentinel.Models;

public sealed class HostResult
{
    public string Address { get; set; } = string.Empty;
    public string? HostName { get; set; }
    public HostStatus Status { get; set; } = HostStatus.Pending;
    public string? MacAddress { get; set; }
    public int? LatencyMs { get; set; }
    public int? Ttl { get; set; }
    public string? DiscoveryMethod { get; set; }
    public List<int> OpenPorts { get; set; } = new();
    public string? OsGuess { get; set; }
    public string? Note { get; set; }

    [JsonIgnore]
    public bool IsAlive => Status == HostStatus.Alive;

    [JsonIgnore]
    public string StatusText => Status switch
    {
        HostStatus.Alive => "在线",
        HostStatus.Offline => "离线",
        HostStatus.Error => "错误",
        HostStatus.Skipped => "已跳过",
        _ => "等待"
    };

    [JsonIgnore]
    public string HostNameDisplay => string.IsNullOrWhiteSpace(HostName) ? "—" : HostName;

    [JsonIgnore]
    public string MacDisplay => string.IsNullOrWhiteSpace(MacAddress) ? "—" : MacAddress;

    [JsonIgnore]
    public string LatencyDisplay => LatencyMs is null ? "—" : $"{LatencyMs} ms";

    [JsonIgnore]
    public string TtlDisplay => Ttl is null ? "—" : Ttl.Value.ToString();

    [JsonIgnore]
    public string DiscoveryDisplay => string.IsNullOrWhiteSpace(DiscoveryMethod) ? "—" : DiscoveryMethod;

    [JsonIgnore]
    public string OpenPortsDisplay => OpenPorts.Count == 0 ? "—" : string.Join(", ", OpenPorts);

    [JsonIgnore]
    public string OsGuessDisplay => string.IsNullOrWhiteSpace(OsGuess) ? "—" : OsGuess;

    [JsonIgnore]
    public string NoteDisplay => string.IsNullOrWhiteSpace(Note) ? "—" : Note;
}
