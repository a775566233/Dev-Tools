using System;
using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using DEV_TOOLS.Models;

namespace DEV_TOOLS.ViewModels.Pages;

public partial class SettingsViewModel : PageViewModelBase
{
    public SettingsViewModel()
        : base("设置", "自定义应用外观与行为偏好", AppIcons.Settings)
    {
        var current = Application.Current?.RequestedThemeVariant;
        _selectedThemeIndex = current == ThemeVariant.Light ? 1
            : current == ThemeVariant.Default ? 2
            : 0;
    }

    public ObservableCollection<string> ThemeOptions { get; } = new()
    {
        "深色模式 (Dark)",
        "浅色模式 (Light)",
        "跟随系统 (Default)"
    };

    [ObservableProperty]
    private int _selectedThemeIndex;

    public string AppVersion => "v0.1.0 (Avalonia 12 / .NET 10)";

    partial void OnSelectedThemeIndexChanged(int value)
    {
        if (Application.Current is null) return;

        Application.Current.RequestedThemeVariant = value switch
        {
            0 => ThemeVariant.Dark,
            1 => ThemeVariant.Light,
            _ => ThemeVariant.Default
        };
    }
}
