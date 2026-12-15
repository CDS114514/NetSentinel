using System.Text.Json;
using NetSentinel.Models;

namespace NetSentinel.Services;

public sealed class SettingsService
{
    public AppSettings Current { get; private set; } = new();
    public string FilePath => AppPaths.SettingsFile;
    public string? LastError { get; private set; }

    public void Load()
    {
        LastError = null;
        var legacyProfileFound = false;
        try
        {
            var text = AppPaths.ReadText(FilePath);
            if (!string.IsNullOrWhiteSpace(text))
            {
                // Older builds stored author information in settings.json. The
                // property is no longer part of AppSettings; drop it on the next
                // successful save so it does not linger on disk.
                legacyProfileFound = text.Contains("\"profile\"", StringComparison.OrdinalIgnoreCase);
                var loaded = JsonSerializer.Deserialize(text, AppJsonContext.Default.AppSettings);
                if (loaded is not null)
                {
                    Current = loaded;
                }
            }
        }
        catch (JsonException ex)
        {
            LastError = $"设置文件格式无效，已使用默认设置：{ex.Message}";
            Current = new AppSettings();
        }
        catch (Exception ex)
        {
            LastError = $"读取设置失败，已使用默认设置：{ex.Message}";
            Current = new AppSettings();
        }

        Normalize(Current);
        if (legacyProfileFound)
        {
            SaveCurrent();
        }
    }

    public bool SaveCurrent()
    {
        try
        {
            var json = JsonSerializer.Serialize(Current, AppJsonContext.Default.AppSettings);
            if (!AppPaths.SaveText(FilePath, json))
            {
                LastError = $"无法写入设置文件：{FilePath}";
                return false;
            }

            LastError = null;
            return true;
        }
        catch (Exception ex)
        {
            LastError = $"保存设置失败：{ex.Message}";
            return false;
        }
    }

    public static void Normalize(AppSettings settings)
    {
        settings.ScanDefaults ??= new ScanDefaults();
        settings.ScanDefaults.ModeIndex = Math.Clamp(settings.ScanDefaults.ModeIndex, 0, 3);
        settings.ScanDefaults.TimeoutMs = Math.Clamp(settings.ScanDefaults.TimeoutMs, 250, 10_000);
        settings.ScanDefaults.Concurrency = Math.Clamp(settings.ScanDefaults.Concurrency, 1, 128);
        settings.ScanDefaults.Retries = Math.Clamp(settings.ScanDefaults.Retries, 1, 3);
        if (string.IsNullOrWhiteSpace(settings.ScanDefaults.TcpPorts))
        {
            settings.ScanDefaults.TcpPorts = "80, 443, 22, 445, 3389, 135, 8080";
        }
    }
}
