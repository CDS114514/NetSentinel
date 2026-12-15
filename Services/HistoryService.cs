using System.Text.Json;
using NetSentinel.Models;

namespace NetSentinel.Services;

public sealed class HistoryService
{
    public const int MaxEntries = 40;
    private readonly List<HistoryEntry> _entries = new();

    public IReadOnlyList<HistoryEntry> Entries => _entries;
    public string? LastError { get; private set; }
    public event EventHandler? Changed;

    public void Load()
    {
        LastError = null;
        try
        {
            var text = AppPaths.ReadText(AppPaths.HistoryFile);
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var archive = JsonSerializer.Deserialize(text, AppJsonContext.Default.HistoryArchive);
            if (archive?.Entries is null)
            {
                return;
            }

            _entries.Clear();
            _entries.AddRange(archive.Entries
                .Where(e => e is not null)
                .OrderByDescending(e => e.StartedAt)
                .Take(MaxEntries));
        }
        catch (JsonException ex)
        {
            LastError = $"历史记录文件格式无效，已忽略旧记录：{ex.Message}";
            _entries.Clear();
        }
        catch (Exception ex)
        {
            LastError = $"读取历史记录失败：{ex.Message}";
            _entries.Clear();
        }
    }

    public void Add(ScanReport report)
    {
        var entry = HistoryEntry.FromReport(report);
        _entries.RemoveAll(e => e.Id == entry.Id);
        _entries.Insert(0, entry);
        while (_entries.Count > MaxEntries)
        {
            _entries.RemoveAt(_entries.Count - 1);
        }

        Save();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        _entries.Clear();
        Save();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Save()
    {
        try
        {
            var archive = new HistoryArchive { Entries = _entries.ToList() };
            var json = JsonSerializer.Serialize(archive, AppJsonContext.Default.HistoryArchive);
            if (!AppPaths.SaveText(AppPaths.HistoryFile, json))
            {
                LastError = $"无法写入历史记录文件：{AppPaths.HistoryFile}";
            }
            else
            {
                LastError = null;
            }
        }
        catch (Exception ex)
        {
            LastError = $"保存历史记录失败：{ex.Message}";
        }
    }

}
