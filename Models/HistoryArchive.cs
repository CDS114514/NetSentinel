namespace NetSentinel.Models;

public sealed class HistoryArchive
{
    public int Version { get; set; } = 1;
    public List<HistoryEntry> Entries { get; set; } = new();
}
