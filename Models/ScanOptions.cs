namespace NetSentinel.Models;

public sealed class ScanOptions
{
    public ScanMode Mode { get; set; } = ScanMode.Auto;
    public int TimeoutMs { get; set; } = 1000;
    public int Concurrency { get; set; } = 32;
    public int Retries { get; set; } = 1;
    public bool ResolveHostNames { get; set; } = true;
    public List<int> TcpPorts { get; set; } = new() { 80, 443, 22, 445, 3389, 135, 8080 };

    public ScanOptions Copy() => new()
    {
        Mode = Mode,
        TimeoutMs = TimeoutMs,
        Concurrency = Concurrency,
        Retries = Retries,
        ResolveHostNames = ResolveHostNames,
        TcpPorts = new List<int>(TcpPorts)
    };
}
