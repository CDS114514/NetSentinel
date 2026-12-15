using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using FluentAvalonia.UI.Controls;
using NetSentinel.Models;
using NetSentinel.Services;

namespace NetSentinel.Views;

public partial class SettingsView : UserControl
{
    private readonly AppServices _services;
    private bool _isLoading;

    public SettingsView() : this(AppServices.CreateInitialized())
    {
    }

    public SettingsView(AppServices services)
    {
        _services = services;
        InitializeComponent();
        ThemeCombo.SelectionChanged += OnThemeChanged;
        Refresh();
    }

    public void Refresh()
    {
        SettingsInfoBar.IsOpen = false;
        _isLoading = true;
        try
        {
            var settings = _services.Settings.Current;
            ThemeCombo.SelectedIndex = ThemeService.ToIndex(settings.Theme);
            DataPathText.Text = AppPaths.DataDirectory;
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void OnThemeChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        var theme = ThemeService.FromIndex(ThemeCombo.SelectedIndex);
        _services.Settings.Current.Theme = theme;
        ThemeService.Apply(theme);
        var themeName = theme switch
        {
            ThemePreference.System => "跟随系统",
            ThemePreference.Light => "浅色",
            ThemePreference.Dark => "深色",
            _ => "深色"
        };
        if (_services.Settings.SaveCurrent())
        {
            ShowInfo(FAInfoBarSeverity.Success, "外观已更新", $"主题已切换为「{themeName}」并保存。");
        }
        else
        {
            ShowInfo(FAInfoBarSeverity.Warning, "外观已更新", $"主题已切换，但设置未能保存：{_services.Settings.LastError}");
        }
    }

    private void OnOpenDataFolderClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = AppPaths.DataDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowInfo(FAInfoBarSeverity.Error, "无法打开数据目录", ex.Message);
        }
    }

    private void ShowInfo(FAInfoBarSeverity severity, string title, string message)
    {
        SettingsInfoBar.Severity = severity;
        SettingsInfoBar.Title = title;
        SettingsInfoBar.Message = message;
        SettingsInfoBar.IsOpen = true;
    }
}
