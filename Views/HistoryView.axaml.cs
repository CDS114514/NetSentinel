using Avalonia.Controls;
using Avalonia.Interactivity;
using FluentAvalonia.UI.Controls;
using NetSentinel.Models;
using NetSentinel.Services;

namespace NetSentinel.Views;

public partial class HistoryView : UserControl
{
    private readonly AppServices _services;

    public HistoryView() : this(AppServices.CreateInitialized())
    {
    }

    public HistoryView(AppServices services)
    {
        _services = services;
        InitializeComponent();
        HistoryList.SelectionChanged += OnHistorySelectionChanged;
    }

    public void Refresh()
    {
        var entries = _services.History.Entries.ToList();
        HistoryList.ItemsSource = entries;
        HistoryCountText.Text = $"{entries.Count} 条";
        HistoryEmpty.IsVisible = entries.Count == 0;
        HistoryList.IsVisible = entries.Count > 0;
        ClearConfirmPanel.IsVisible = false;
        ClearButton.IsVisible = true;

        if (entries.Count > 0)
        {
            HistoryList.SelectedIndex = 0;
            ShowDetails(entries[0]);
        }
        else
        {
            DetailRoot.IsVisible = false;
            DetailEmpty.IsVisible = true;
        }

        if (!string.IsNullOrWhiteSpace(_services.History.LastError))
        {
            ShowNotice(FAInfoBarSeverity.Warning, "历史记录提示", _services.History.LastError!);
        }
        else
        {
            HistoryNoticeBar.IsOpen = false;
        }
    }

    private void OnHistorySelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (HistoryList.SelectedItem is HistoryEntry entry)
        {
            ShowDetails(entry);
        }
        else
        {
            DetailRoot.IsVisible = false;
            DetailEmpty.IsVisible = true;
        }
    }

    private void ShowDetails(HistoryEntry entry)
    {
        DetailEmpty.IsVisible = false;
        DetailRoot.IsVisible = true;
        DetailTargetText.Text = entry.TargetInput;
        DetailModeText.Text = entry.ModeDisplay;
        DetailStatusText.Text = entry.StatusDisplay;
        DetailDateText.Text = entry.DateDisplay;
        DetailTotalText.Text = entry.TotalTargets.ToString();
        DetailAliveText.Text = entry.AliveCount.ToString();
        DetailOfflineText.Text = entry.OfflineCount.ToString();
        DetailDurationText.Text = entry.DurationDisplay;
        DetailHostCountText.Text = $"{entry.AliveHosts.Count} 台";
        HistoryHostsGrid.ItemsSource = entry.AliveHosts;
        AliveHostsEmpty.IsVisible = entry.AliveHosts.Count == 0;
    }

    private void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
        Refresh();
        if (!string.IsNullOrWhiteSpace(_services.History.LastError))
        {
            ShowNotice(FAInfoBarSeverity.Warning, "刷新失败", _services.History.LastError!);
        }
        else
        {
            ShowNotice(FAInfoBarSeverity.Success, "已刷新", "已重新读取本机历史记录。");
        }
    }

    private void OnClearClick(object? sender, RoutedEventArgs e)
    {
        if (_services.History.Entries.Count == 0)
        {
            ShowNotice(FAInfoBarSeverity.Informational, "没有记录", "当前没有可清空的历史记录。");
            return;
        }

        ClearButton.IsVisible = false;
        ClearConfirmPanel.IsVisible = true;
    }

    private void OnCancelClearClick(object? sender, RoutedEventArgs e)
    {
        ClearConfirmPanel.IsVisible = false;
        ClearButton.IsVisible = true;
    }

    private void OnConfirmClearClick(object? sender, RoutedEventArgs e)
    {
        _services.History.Clear();
        ClearConfirmPanel.IsVisible = false;
        ClearButton.IsVisible = true;
        Refresh();
        if (!string.IsNullOrWhiteSpace(_services.History.LastError))
        {
            ShowNotice(FAInfoBarSeverity.Error, "清空失败", _services.History.LastError!);
        }
        else
        {
            ShowNotice(FAInfoBarSeverity.Success, "已清空", "本机历史记录已清空。");
        }
    }

    private void ShowNotice(FAInfoBarSeverity severity, string title, string message)
    {
        HistoryNoticeBar.Severity = severity;
        HistoryNoticeBar.Title = title;
        HistoryNoticeBar.Message = message;
        HistoryNoticeBar.IsOpen = true;
    }
}
