namespace NetSentinel.Models;

public sealed class JsonExportDocument
{
    public string Product { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public DateTimeOffset GeneratedAt { get; set; }
    public ScanReport Report { get; set; } = new();
}
