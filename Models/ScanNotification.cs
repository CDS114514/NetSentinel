namespace NetSentinel.Models;

public sealed class ScanNotification
{
    public HostResult Host { get; init; } = new();
    public int Completed { get; init; }
    public int Total { get; init; }
    public int Alive { get; init; }
    public int Offline { get; init; }
    public int Errors { get; init; }
    public int Skipped { get; init; }
}
