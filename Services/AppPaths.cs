using System.Text;

namespace NetSentinel.Services;

public static class AppPaths
{
    private static readonly Lazy<string> DataDirectoryLazy = new(ResolveDataDirectory);

    public static string DataDirectory => DataDirectoryLazy.Value;
    public static string HistoryFile => Path.Combine(DataDirectory, "history.json");
    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    public static bool SaveText(string path, string content)
    {
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
            File.WriteAllText(tempPath, content, new UTF8Encoding(false));
            File.Move(tempPath, path, overwrite: true);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static string? ReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string ResolveDataDirectory()
    {
        var candidates = new List<string>();
        var env = Environment.GetEnvironmentVariable("NETSENTINEL_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(env))
        {
            candidates.Add(env);
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            candidates.Add(Path.Combine(localAppData, "NetSentinel"));
        }

        candidates.Add(Path.Combine(AppContext.BaseDirectory, "data"));
        candidates.Add(Path.Combine(Path.GetTempPath(), "NetSentinel"));

        foreach (var candidate in candidates)
        {
            try
            {
                var fullPath = Path.GetFullPath(candidate);
                Directory.CreateDirectory(fullPath);
                var probe = Path.Combine(fullPath, $".write-test-{Guid.NewGuid():N}");
                File.WriteAllText(probe, string.Empty);
                File.Delete(probe);
                return fullPath;
            }
            catch (Exception)
            {
                // Try the next writable location.
            }
        }

        return Path.Combine(AppContext.BaseDirectory, "data");
    }
}
