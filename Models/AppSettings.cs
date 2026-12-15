namespace NetSentinel.Models;

public sealed class ScanDefaults
{
    public int ModeIndex { get; set; }
    public int TimeoutMs { get; set; } = 1000;
    public int Concurrency { get; set; } = 32;
    public int Retries { get; set; } = 1;
    public bool ResolveHostNames { get; set; } = true;
    public string TcpPorts { get; set; } = "80, 443, 22, 445, 3389, 135, 8080";
}

public sealed class AppSettings
{
    public ThemePreference Theme { get; set; } = ThemePreference.Dark;
    public ScanDefaults ScanDefaults { get; set; } = new();
}
