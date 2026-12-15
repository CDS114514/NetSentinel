namespace NetSentinel.Services;

public sealed class AppServices
{
    public SettingsService Settings { get; } = new();
    public HistoryService History { get; } = new();
    public HostScanner Scanner { get; } = new();

    public void Initialize()
    {
        Settings.Load();
        History.Load();
        ThemeService.Apply(Settings.Current.Theme);
    }

    public static AppServices CreateInitialized()
    {
        var services = new AppServices();
        services.Initialize();
        return services;
    }
}
