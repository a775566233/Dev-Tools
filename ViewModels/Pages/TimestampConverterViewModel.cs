using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DEV_TOOLS.Models;

namespace DEV_TOOLS.ViewModels.Pages;

public partial class TimestampConverterViewModel : PageViewModelBase
{
    public TimestampConverterViewModel()
        : base("时间戳转换", "时间戳转换工具 ", AppIcons.Clock)
    {
        SetNow();
    }

    [ObservableProperty]
    private string _unixSecondsText = string.Empty;

    [ObservableProperty]
    private string _localTimeText = string.Empty;

    [ObservableProperty]
    private string _utcTimeText = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;
    
    public ObservableCollection<string> TimeZoneIds { get; } = new(
        TimeZoneInfo.GetSystemTimeZones()
            .Select(tz => tz.Id)
            .OrderBy(id => id, StringComparer.Ordinal));
    
    [ObservableProperty]
    private string? _selectedTimeZoneId = TimeZoneInfo.Local.Id; // 默认选中当前系统时区

    [RelayCommand]
    private void SetNow()
    {
        var now = DateTimeOffset.Now;
        UnixSecondsText = now.ToUnixTimeSeconds().ToString();
        LocalTimeText = now.ToString("yyyy-MM-dd HH:mm:ss");
        UtcTimeText = now.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'");
        StatusMessage = "已更新为当前时间";
    }

    [RelayCommand]
    private void ConvertFromUnix()
    {
        if (long.TryParse(UnixSecondsText.Trim(), out var value))
        {
            try
            {
                var dto = Math.Abs(value) > 99_999_999_999
                    ? DateTimeOffset.FromUnixTimeMilliseconds(value)
                    : DateTimeOffset.FromUnixTimeSeconds(value);

                LocalTimeText = dto.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
                UtcTimeText = dto.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'");
                StatusMessage = "转换成功";
                return;
            }
            catch (ArgumentOutOfRangeException)
            {
            }
        }

        StatusMessage = "请输入有效的秒级或毫秒级 Unix 时间戳";
    }
}
