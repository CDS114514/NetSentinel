using Avalonia.Controls;
using Avalonia.Interactivity;
using FluentAvalonia.UI.Controls;
using NetSentinel.Services;

namespace NetSentinel.Views;

public partial class DashboardView : UserControl
{
    private readonly AppServices _services;

    public event Action? NewScanRequested;
    public event Action<string>? ScanRangeRequested;
    public event Action? OpenHistoryRequested;

    public DashboardView() : this(AppServices.CreateInitialized())
    {
    }

    public DashboardView(AppServices services)
    {
        _services = services;
        InitializeComponent();
    }

    public void Refresh()
    {
        NoticeBar.IsOpen = false;

        var subnets = LocalNetwork.GetSubnets();
        InterfacesList.ItemsSource = subnets;
        InterfacesEmpty.IsVisible = subnets.Count == 0;
        var primary = LocalNetwork.GetPrimarySubnet();

        LocalIpText.Text = primary?.LocalAddress ?? "未检测到";
        LocalInterfaceText.Text = primary is null
            ? "未检测到可用的 IPv4 网卡"
            : $"{primary.InterfaceName} · {primary.InterfaceDescription}";
        LocalCidrText.Text = primary is null ? "—" : LocalNetwork.SuggestScanRange(primary);

        var entries = _services.History.Entries;
        HistoryCountText.Text = entries.Count.ToString();
        var recent = entries.Take(3).ToList();
        RecentList.ItemsSource = recent;
        RecentList.IsVisible = recent.Count > 0;
        RecentEmpty.IsVisible = recent.Count == 0;

        var last = entries.FirstOrDefault();
        LastAliveText.Text = last is null ? "—" : last.AliveCount.ToString();
        LastAliveSubText.Text = last is null
            ? "尚无扫描记录"
            : $"/ {last.TotalTargets} 台目标 · {last.ShortDateDisplay}";
    }

    private void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
        Refresh();
        ShowNotice(FAInfoBarSeverity.Success, "已刷新", "已重新读取本机网络与最近扫描记录。");
    }

    private void OnNewScanClick(object? sender, RoutedEventArgs e) => NewScanRequested?.Invoke();

    private void OnOpenHistoryClick(object? sender, RoutedEventArgs e) => OpenHistoryRequested?.Invoke();

    private void OnScanLocalSubnetClick(object? sender, RoutedEventArgs e)
    {
        var primary = LocalNetwork.GetPrimarySubnet();
        if (primary is null)
        {
            ShowNotice(FAInfoBarSeverity.Warning, "未检测到可用网卡", "请先连接网络，或在扫描任务页手动输入目标地址。");
            return;
        }

        ScanRangeRequested?.Invoke(LocalNetwork.SuggestScanRange(primary));
    }

    private void ShowNotice(FAInfoBarSeverity severity, string title, string message)
    {
        NoticeBar.Severity = severity;
        NoticeBar.Title = title;
        NoticeBar.Message = message;
        NoticeBar.IsOpen = true;
    }
}
