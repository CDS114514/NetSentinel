using Avalonia.Controls;
using FluentAvalonia.UI.Controls;
using NetSentinel.Services;
using NetSentinel.Views;

namespace NetSentinel;

public partial class MainWindow : Window
{
    private readonly AppServices _services;
    private readonly DashboardView _dashboard;
    private readonly ScanView _scan;
    private readonly HistoryView _history;
    private readonly SettingsView _settings;
    private readonly AboutView _about;

    public MainWindow() : this(AppServices.CreateInitialized())
    {
    }

    public MainWindow(AppServices services)
    {
        _services = services;
        InitializeComponent();

        _dashboard = new DashboardView(services);
        _scan = new ScanView(services);
        _history = new HistoryView(services);
        _settings = new SettingsView(services);
        _about = new AboutView();

        _dashboard.NewScanRequested += () => NavigateTo("scan");
        _dashboard.ScanRangeRequested += target =>
        {
            _scan.PrefillTarget(target);
            NavigateTo("scan");
        };
        _dashboard.OpenHistoryRequested += () => NavigateTo("history");

        PageHost.Content = _dashboard;
        Nav.SelectionChanged += OnNavSelectionChanged;
        Loaded += OnLoaded;
        Closing += (_, _) => _scan.StopIfRunning();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen is null)
        {
            return;
        }

        var maxWidth = screen.WorkingArea.Width / screen.Scaling - 20;
        var maxHeight = screen.WorkingArea.Height / screen.Scaling - 20;
        if (maxWidth > 0 && Width > maxWidth)
        {
            MinWidth = Math.Min(MinWidth, maxWidth);
            Width = maxWidth;
        }

        if (maxHeight > 0 && Height > maxHeight)
        {
            MinHeight = Math.Min(MinHeight, maxHeight);
            Height = maxHeight;
        }
    }

    private void OnLoaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        Nav.SelectedItem = NavDashboard;
        ShowPage("dashboard");
    }

    private void OnNavSelectionChanged(object? sender, FANavigationViewSelectionChangedEventArgs e)
    {
        if (e.SelectedItem is FANavigationViewItem { Tag: string key })
        {
            ShowPage(key);
        }
    }

    private void NavigateTo(string key)
    {
        var item = key switch
        {
            "dashboard" => NavDashboard,
            "scan" => NavScan,
            "history" => NavHistory,
            "settings" => NavSettings,
            "about" => NavAbout,
            _ => null
        };

        if (item is null)
        {
            return;
        }

        if (ReferenceEquals(Nav.SelectedItem, item))
        {
            ShowPage(key);
        }
        else
        {
            Nav.SelectedItem = item;
        }
    }

    private void ShowPage(string key)
    {
        UserControl? page = key switch
        {
            "dashboard" => _dashboard,
            "scan" => _scan,
            "history" => _history,
            "settings" => _settings,
            "about" => _about,
            _ => null
        };

        if (page is null)
        {
            return;
        }

        PageHost.Content = page;
        switch (page)
        {
            case DashboardView dashboard:
                dashboard.Refresh();
                break;
            case HistoryView history:
                history.Refresh();
                break;
            case SettingsView settings:
                settings.Refresh();
                break;
        }
    }
}
