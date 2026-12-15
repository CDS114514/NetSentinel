using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using FluentAvalonia.UI.Controls;
using NetSentinel.Converters;
using NetSentinel.Models;
using NetSentinel.Services;

namespace NetSentinel.Views;

public partial class ScanView : UserControl
{
    private readonly AppServices _services;
    private readonly ObservableCollection<HostResult> _results = new();
    private readonly ObservableCollection<HostResult> _filtered = new();

    private ScanReport? _report;
    private CancellationTokenSource? _cts;
    private bool _isBusy;
    private bool _isScanning;
    private bool _isExporting;
    private bool _suppressFilter;
    private int _filterIndex;

    public ScanView() : this(AppServices.CreateInitialized())
    {
    }

    public ScanView(AppServices services)
    {
        _services = services;
        InitializeComponent();
        ResultsGrid.ItemsSource = _filtered;

        ApplyDefaults();
        ModeCombo.SelectionChanged += OnModeChanged;
        FilterCombo.SelectionChanged += OnFilterChanged;

        _filterIndex = Math.Max(0, FilterCombo.SelectedIndex);
        UpdateModeUi();
        UpdateUiState();
        UpdateEmptyState();
    }

    public void PrefillTarget(string target)
    {
        if (_isBusy || string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        TargetBox.Text = target;
        AuthorizeCheck.IsChecked = false;
        HideInfo();
        TargetBox.Focus();
    }

    public void StopIfRunning()
    {
        if (_isScanning)
        {
            _cts?.Cancel();
        }
    }

    private void ApplyDefaults()
    {
        var defaults = _services.Settings.Current.ScanDefaults;
        ModeCombo.SelectedIndex = Math.Clamp(defaults.ModeIndex, 0, 3);
        TimeoutBox.Value = Math.Clamp(defaults.TimeoutMs, 250, 10_000);
        ConcurrencyBox.Value = Math.Clamp(defaults.Concurrency, 1, 128);
        RetriesBox.Value = Math.Clamp(defaults.Retries, 1, 3);
        PortsBox.Text = defaults.TcpPorts;
        ResolveDnsBox.IsChecked = defaults.ResolveHostNames;
    }

    private void UpdateModeUi()
    {
        var index = ModeCombo.SelectedIndex < 0 ? 0 : ModeCombo.SelectedIndex;
        PortsPanel.IsEnabled = index is 0 or 2;
        ModeHintText.Text = index switch
        {
            0 => "先尝试 ARP 与 ICMP，再探测 TCP 端口；任一探测路径成功即判定在线。",
            1 => "发送 ICMP Echo 请求；部分主机可能屏蔽 ICMP，从而显示为离线。",
            2 => "尝试连接所选 TCP 端口，任一端口开放即判定在线。",
            _ => "通过 ARP 获取局域网主机 MAC；仅对与本机处于同一网段的目标有效。"
        };
    }

    private void UpdateUiState()
    {
        StartButton.IsEnabled = !_isBusy && !_isExporting;
        StartButtonText.Text = _isBusy ? (_isScanning ? "扫描中…" : "解析中…") : "开始扫描";
        LeftPanel.IsEnabled = !_isBusy && !_isExporting;
        StopButton.IsVisible = _isScanning;
        StopButton.IsEnabled = _isScanning;

        var canExport = !_isBusy && !_isExporting && _report is not null;
        ExportCsvButton.IsEnabled = canExport;
        ExportHtmlButton.IsEnabled = canExport;
        ExportJsonButton.IsEnabled = canExport;
    }

    private void UpdateEmptyState()
    {
        EmptyPanel.IsVisible = _filtered.Count == 0;
        if (_results.Count == 0)
        {
            EmptyTitleText.Text = _isBusy ? "正在探测目标…" : "结果将在这里实时出现";
        }
        else
        {
            EmptyTitleText.Text = _filterIndex switch
            {
                1 => "当前筛选条件下没有在线主机",
                2 => "当前筛选条件下没有离线或异常主机",
                _ => "没有可显示的探测结果"
            };
        }
    }

    private async void OnStartScanClick(object? sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        HideInfo();
        if (AuthorizeCheck.IsChecked != true)
        {
            ShowInfo(FAInfoBarSeverity.Warning, "需要授权确认", "请先勾选授权确认，再开始扫描。");
            return;
        }

        var targetText = TargetBox.Text?.Trim() ?? string.Empty;
        if (targetText.Length == 0)
        {
            ShowInfo(FAInfoBarSeverity.Error, "请输入目标", "请输入至少一个已授权的 IPv4 地址、CIDR、地址范围或主机名。");
            TargetBox.Focus();
            return;
        }

        _isBusy = true;
        UpdateUiState();

        try
        {
            var parsed = await TargetParser.ParseAsync(targetText).ConfigureAwait(true);
            var modeIndex = Math.Clamp(ModeCombo.SelectedIndex, 0, 3);
            var mode = (ScanMode)modeIndex;

            var ports = new List<int>();
            if (mode is ScanMode.Auto or ScanMode.Tcp)
            {
                ports = TargetParser.ParsePorts(PortsBox.Text);
            }

            var options = new ScanOptions
            {
                Mode = mode,
                TimeoutMs = GetValue(TimeoutBox.Value, 1000),
                Concurrency = GetValue(ConcurrencyBox.Value, 32),
                Retries = GetValue(RetriesBox.Value, 1),
                ResolveHostNames = ResolveDnsBox.IsChecked == true,
                TcpPorts = ports
            };

            SaveDefaults(modeIndex, options);

            _report = null;
            _results.Clear();
            _filtered.Clear();
            _filterIndex = 0;
            _suppressFilter = true;
            FilterCombo.SelectedIndex = 0;
            _suppressFilter = false;

            DetailPanel.IsVisible = false;
            ResultsGrid.SelectedItem = null;
            EmptyPanel.IsVisible = true;
            EmptyTitleText.Text = "正在探测目标…";
            ResultCountText.Text = "0 条";
            TotalCountText.Text = parsed.Targets.Count.ToString();
            ProcessedCountText.Text = "0";
            AliveCountText.Text = "0";
            OfflineCountText.Text = "0";
            ScanProgress.Value = 0;
            ProgressPercentText.Text = "0%";
            StatusTitleText.Text = "正在准备扫描";
            StatusDetailText.Text = $"{parsed.Targets.Count} 台目标 · {mode.ToDisplayName()}";

            _cts = new CancellationTokenSource();
            _isScanning = true;
            UpdateUiState();
            if (parsed.Warnings.Count > 0)
            {
                ShowInfo(FAInfoBarSeverity.Informational, "目标已整理", string.Join(" ", parsed.Warnings));
            }

            var progress = new Progress<ScanNotification>(HandleProgress);
            var report = await _services.Scanner
                .ScanAsync(targetText, parsed.Targets, options, progress, _cts.Token)
                .ConfigureAwait(true);

            _report = report;
            RebuildResults(report);

            ShowReport(report);
            if (report.Results.Count > 0)
            {
                _services.History.Add(report);
                if (!string.IsNullOrWhiteSpace(_services.History.LastError))
                {
                    ShowInfo(FAInfoBarSeverity.Warning, "历史记录未保存", _services.History.LastError!);
                }
            }
        }
        catch (UserInputException ex)
        {
            ShowInfo(FAInfoBarSeverity.Error, "请检查输入", ex.Message);
        }
        catch (OperationCanceledException)
        {
            ShowInfo(FAInfoBarSeverity.Informational, "已取消", "本次操作已取消。");
        }
        catch (Exception ex)
        {
            ShowInfo(FAInfoBarSeverity.Error, "扫描失败", ex.Message);
        }
        finally
        {
            _isScanning = false;
            _cts?.Dispose();
            _cts = null;
            _isBusy = false;
            UpdateUiState();
            UpdateEmptyState();
        }
    }

    private async void OnStopClick(object? sender, RoutedEventArgs e)
    {
        if (!_isScanning)
        {
            return;
        }

        StopButton.IsEnabled = false;
        ShowInfo(FAInfoBarSeverity.Informational, "正在停止", "已请求取消扫描，等待当前探测返回……");
        _cts?.Cancel();
        await Task.CompletedTask;
    }

    private void HandleProgress(ScanNotification notification)
    {
        _results.Add(notification.Host);
        if (MatchesFilter(notification.Host))
        {
            _filtered.Add(notification.Host);
        }

        TotalCountText.Text = notification.Total.ToString();
        ProcessedCountText.Text = notification.Completed.ToString();
        AliveCountText.Text = notification.Alive.ToString();
        OfflineCountText.Text = notification.Offline.ToString();
        ResultCountText.Text = $"{_results.Count} 条";

        var percent = notification.Total == 0
            ? 0
            : Math.Clamp(notification.Completed * 100.0 / notification.Total, 0, 100);
        ScanProgress.Value = percent;
        ProgressPercentText.Text = $"{Math.Round(percent):0}%";
        StatusTitleText.Text = "正在探测";
        StatusDetailText.Text = $"当前 {notification.Host.Address} · {notification.Host.StatusText}";
        UpdateEmptyState();
    }

    private void RebuildResults(ScanReport report)
    {
        _results.Clear();
        _filtered.Clear();
        foreach (var result in report.Results)
        {
            _results.Add(result);
            if (MatchesFilter(result))
            {
                _filtered.Add(result);
            }
        }

        ResultCountText.Text = $"{_results.Count} 条";
        UpdateEmptyState();
    }

    private void ShowReport(ScanReport report)
    {
        TotalCountText.Text = report.TotalTargets.ToString();
        ProcessedCountText.Text = report.CompletedCount.ToString();
        AliveCountText.Text = report.AliveCount.ToString();
        OfflineCountText.Text = report.OfflineCount.ToString();
        ResultCountText.Text = $"{_results.Count} 条";

        var percent = report.TotalTargets == 0
            ? 0
            : Math.Clamp(report.CompletedCount * 100.0 / report.TotalTargets, 0, 100);
        ScanProgress.Value = percent;
        ProgressPercentText.Text = $"{Math.Round(percent):0}%";

        if (report.Cancelled)
        {
            StatusTitleText.Text = "扫描已停止";
            StatusDetailText.Text = $"已完成 {report.CompletedCount} / {report.TotalTargets} 台 · 已保留部分结果";
            ShowInfo(FAInfoBarSeverity.Warning, "扫描已停止", "已完成的结果已经保留，可继续导出或查看。");
        }
        else
        {
            StatusTitleText.Text = "扫描完成";
            var extra = report.ErrorCount + report.SkippedCount > 0
                ? $" · 异常 {report.ErrorCount + report.SkippedCount}"
                : string.Empty;
            StatusDetailText.Text = $"用时 {report.DurationDisplay} · 在线 {report.AliveCount} · 离线 {report.OfflineCount}{extra}";
            ShowInfo(
                report.AliveCount > 0 ? FAInfoBarSeverity.Success : FAInfoBarSeverity.Informational,
                "扫描完成",
                report.AliveCount > 0
                    ? $"共完成 {report.CompletedCount} 台目标的探测，发现 {report.AliveCount} 台在线主机。"
                    : $"共完成 {report.CompletedCount} 台目标的探测，未发现在线主机。");
        }

        UpdateEmptyState();
        UpdateUiState();
    }

    private void OnResultSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ResultsGrid.SelectedItem is not HostResult host)
        {
            DetailPanel.IsVisible = false;
            return;
        }

        DetailPanel.IsVisible = true;
        DetailStatusDot.Fill = HostStatusToBrushConverter.BrushFor(host.Status);
        DetailAddressText.Text = host.Address;
        DetailHostNameText.Text = host.HostNameDisplay;
        DetailMacText.Text = host.MacDisplay;
        DetailDiscoveryText.Text = host.DiscoveryDisplay;
        DetailTtlText.Text = host.TtlDisplay;
        DetailOsText.Text = host.OsGuessDisplay;
        DetailNoteText.Text = host.NoteDisplay;
    }

    private void OnFilterChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressFilter)
        {
            return;
        }

        _filterIndex = Math.Max(0, FilterCombo.SelectedIndex);
        _filtered.Clear();
        foreach (var result in _results)
        {
            if (MatchesFilter(result))
            {
                _filtered.Add(result);
            }
        }

        ResultsGrid.SelectedItem = null;
        DetailPanel.IsVisible = false;
        UpdateEmptyState();
    }

    private bool MatchesFilter(HostResult result) => _filterIndex switch
    {
        1 => result.Status == HostStatus.Alive,
        2 => result.Status != HostStatus.Alive,
        _ => true
    };

    private void OnModeChanged(object? sender, SelectionChangedEventArgs e) => UpdateModeUi();

    private void OnLocalSubnetClick(object? sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        var primary = LocalNetwork.GetPrimarySubnet();
        if (primary is null)
        {
            ShowInfo(FAInfoBarSeverity.Warning, "未检测到可用网卡", "请先连接网络，或手动输入目标地址。");
            return;
        }

        TargetBox.Text = LocalNetwork.SuggestScanRange(primary);
        AuthorizeCheck.IsChecked = false;
        ShowInfo(
            FAInfoBarSeverity.Informational,
            "已填入本机网段",
            $"已填入 {TargetBox.Text}。请确认已获得该网段的扫描授权。");
        TargetBox.Focus();
    }

    private void OnClearTargetsClick(object? sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        TargetBox.Text = string.Empty;
        HideInfo();
    }

    private async void OnCopyIpClick(object? sender, RoutedEventArgs e)
    {
        if (ResultsGrid.SelectedItem is not HostResult host)
        {
            return;
        }

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
        {
            return;
        }

        try
        {
            await clipboard.SetTextAsync(host.Address);
            ShowInfo(FAInfoBarSeverity.Success, "已复制", $"已复制 IP 地址 {host.Address}。");
        }
        catch (Exception ex)
        {
            ShowInfo(FAInfoBarSeverity.Error, "复制失败", ex.Message);
        }
    }

    private async void OnExportCsvClick(object? sender, RoutedEventArgs e)
    {
        var report = _report;
        if (report is null)
        {
            return;
        }

        await ExportReportAsync(
            "csv",
            "CSV 表格",
            "导出扫描结果（CSV）",
            (stream, token) => ExportService.ExportCsvAsync(stream, report, token));
    }

    private async void OnExportHtmlClick(object? sender, RoutedEventArgs e)
    {
        var report = _report;
        if (report is null)
        {
            return;
        }

        await ExportReportAsync(
            "html",
            "HTML 报告",
            "导出扫描报告（HTML）",
            (stream, token) => ExportService.ExportHtmlAsync(stream, report, token));
    }

    private async void OnExportJsonClick(object? sender, RoutedEventArgs e)
    {
        var report = _report;
        if (report is null)
        {
            return;
        }

        await ExportReportAsync(
            "json",
            "JSON 数据",
            "导出扫描结果（JSON）",
            (stream, token) => ExportService.ExportJsonAsync(stream, report, token));
    }

    private async Task ExportReportAsync(
        string extension,
        string fileTypeName,
        string title,
        Func<Stream, CancellationToken, Task> writer)
    {
        if (_isExporting || _isBusy)
        {
            return;
        }

        var window = TopLevel.GetTopLevel(this) as Window;
        if (window is null)
        {
            return;
        }

        _isExporting = true;
        UpdateUiState();
        try
        {
            var fileType = new FilePickerFileType(fileTypeName)
            {
                Patterns = new[] { $"*.{extension}" }
            };
            var file = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = title,
                SuggestedFileName = $"NetSentinel_{DateTime.Now:yyyyMMdd_HHmmss}.{extension}",
                DefaultExtension = extension,
                FileTypeChoices = new[] { fileType },
                ShowOverwritePrompt = true
            });

            if (file is null)
            {
                return;
            }

            await using var stream = await file.OpenWriteAsync();
            await writer(stream, CancellationToken.None);
            ShowInfo(FAInfoBarSeverity.Success, "导出成功", $"已保存为 {file.Name}。");
        }
        catch (Exception ex)
        {
            ShowInfo(FAInfoBarSeverity.Error, "导出失败", ex.Message);
        }
        finally
        {
            _isExporting = false;
            UpdateUiState();
        }
    }

    private void SaveDefaults(int modeIndex, ScanOptions options)
    {
        var defaults = _services.Settings.Current.ScanDefaults;
        defaults.ModeIndex = modeIndex;
        defaults.TimeoutMs = options.TimeoutMs;
        defaults.Concurrency = options.Concurrency;
        defaults.Retries = options.Retries;
        defaults.ResolveHostNames = options.ResolveHostNames;
        defaults.TcpPorts = PortsBox.Text ?? defaults.TcpPorts;
        _services.Settings.SaveCurrent();
    }

    private static int GetValue(decimal? value, int fallback)
        => value is null ? fallback : Convert.ToInt32(value.Value);

    private void ShowInfo(FAInfoBarSeverity severity, string title, string message)
    {
        ScanInfoBar.Severity = severity;
        ScanInfoBar.Title = title;
        ScanInfoBar.Message = message;
        ScanInfoBar.IsOpen = true;
    }

    private void HideInfo()
    {
        ScanInfoBar.IsOpen = false;
    }
}
