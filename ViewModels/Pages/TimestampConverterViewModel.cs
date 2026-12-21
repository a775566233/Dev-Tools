using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DEV_TOOLS.Enum;
using DEV_TOOLS.Models;
using DEV_TOOLS.Util;

namespace DEV_TOOLS.ViewModels.Pages;

public partial class TimestampConverterViewModel : PageViewModelBase
{
    private static readonly long MinUnixMilliseconds = DateTimeOffset.MinValue.ToUnixTimeMilliseconds();
    private static readonly long MaxUnixMilliseconds = DateTimeOffset.MaxValue.ToUnixTimeMilliseconds();

    private bool _isSyncing;
    private bool _isViewAttached = true;
    private readonly DispatcherTimer _syncTimer;

    public DateTimeParts DateParts { get; } = new();

    public TimestampConverterViewModel()
        : base("时间戳转换", "时间戳转换工具 ", AppIcons.Clock)
    {
        _syncTimer = new DispatcherTimer
        {
            Interval = GetSyncInterval(SelectedTimeBucket)
        };
        _syncTimer.Tick += OnSyncTimerTick;

        DateParts.PartsChanged += OnDatePartsChanged;
        SetNow();
        //SelectedTimeZoneId = TimeZoneInfo.Local.Id;
    }

    [ObservableProperty]
    private bool _isTimeSyncEnabled;

    public void OnViewAttached()
    {
        _isViewAttached = true;
        if (IsTimeSyncEnabled)
        {
            SetNow();
            _syncTimer.Start();
        }
    }

    public void OnViewDetached()
    {
        _isViewAttached = false;
        _syncTimer.Stop();
    }

    partial void OnIsTimeSyncEnabledChanged(bool value)
    {
        if (value)
        {
            _syncTimer.Interval = GetSyncInterval(SelectedTimeBucket);
            SetNow();
            if (_isViewAttached)
            {
                _syncTimer.Start();
            }
        }
        else
        {
            _syncTimer.Stop();
        }
    }

    private void OnSyncTimerTick(object? sender, EventArgs e)
    {
        SetNow();
    }

    private static TimeSpan GetSyncInterval(TimeBucket bucket) =>
        bucket == TimeBucket.Millisecond
            ? TimeSpan.FromMilliseconds(50)
            : TimeSpan.FromMilliseconds(250);

    [ObservableProperty]
    private string _unixSecondsText = string.Empty;

    [ObservableProperty]
    private string _localTimeText = string.Empty;

    [ObservableProperty]
    private string _utcTimeText = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;
    
    [ObservableProperty]
    private TimeZoneInfo? _currentTimeZoneInfo;
    
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayIsEnableDaylightSavingTime))]
    private bool? _isEnableDaylightSavingTime;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DisplayInDaylightSavingTime))]
    private bool? _isInDaylightSavingTime;

    [ObservableProperty]
    private DateTimeOffset? _currentDateTimeOffset;
    
    [ObservableProperty]
    private string? _displayCurrentDateTimeOffset;
    
    [ObservableProperty]
    private DateTimeOffset? _currentUtcDateTimeOffset;
    
    [ObservableProperty]
    private string? _displayCurrentUtcDateTimeOffset;

    [ObservableProperty]
    private TimeSpan _currentOffset;

    [ObservableProperty] 
    private TimeBucket[] _timeBucketOptions = System.Enum.GetValues(typeof(TimeBucket)).Cast<TimeBucket>().ToArray();

    [ObservableProperty] 
    private TimeBucket _selectedTimeBucket = TimeBucket.Millisecond;
    
    [ObservableProperty]
    private long? _currentTicks;
    
    [ObservableProperty]
    private long? _currentTimestamp;

    [ObservableProperty] 
    private string[] _formatterOptions =
    [
        "yyyy-MM-ddTHH:mm:ssZ",
        "yyyy-MM-ddTHH:mm:ss.fffzzz",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm:ss.fff",
        "yyyy-MM-dd",
        "yyyy-MM",
        "yyyy",
        "HH:mm:ss",
        "yyyy/MM/dd",
        "MM/dd/yyyy",
        "dd/MM/yyyy",
        "yyyyMMdd",
        "yyyyMMddHHmmss",
        "yyyyMMddHHmmssfff",
    ];

    [ObservableProperty] 
    private string _selectedFormatter = "yyyy-MM-dd HH:mm:ss.fff";

    public string DisplayIsEnableDaylightSavingTime
    {
        get
        {
            if (IsEnableDaylightSavingTime == null)
            {
                return "未选择时区";
            }
            if (IsEnableDaylightSavingTime.Value)
            {
                return "实行夏令时";
            } 
            return "未实行夏令时";
        }
    }

    public string DisplayInDaylightSavingTime
    {
        get
        {
            if (IsInDaylightSavingTime == null)
            {
                return "未选择时区";
            }
            if (IsInDaylightSavingTime.Value)
            {
                return "处于夏令时";
            } 
            return "未处于夏令时";
        }
    }
    public ObservableCollection<string> TimeZoneIds { get; } = new(
        TimeZoneInfo.GetSystemTimeZones()
            .Select(tz => tz.Id)
            .OrderBy(id => id, StringComparer.Ordinal));
    
    [ObservableProperty]
    private string? _selectedTimeZoneId = null; // 默认选中当前系统时区
    
    [ObservableProperty]
    private string? _customTimeStamp = null;

    partial void OnSelectedTimeZoneIdChanged(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        // 已有时间时，切换时区保持同一时刻并同步目标时区的展示和拆分输入框
        if (CurrentUtcDateTimeOffset.HasValue)
        {
            ApplyUtcDateTimeOffset(CurrentUtcDateTimeOffset.Value, updateTimestamp: true);
            return;
        }

        SetNow();
    }

    partial void OnSelectedFormatterChanged(string value)
    {
        SetDateTimeOffsetFromFormatter();
    }

    partial void OnSelectedTimeBucketChanged(TimeBucket value)
    {
        _syncTimer.Interval = GetSyncInterval(value);

        _isSyncing = true;
        try
        {
            SetTimestamp();
            SetDateTimeOffsetFromFormatter();
        }
        finally
        {
            _isSyncing = false;
        }
    }

    partial void OnCurrentTimestampChanged(long? value)
    {
        if (_isSyncing || !value.HasValue)
        {
            return;
        }

        // 用户手动修改时间戳时，自动暂停实时时钟同步，避免输入被下一帧覆盖
        if (IsTimeSyncEnabled)
        {
            IsTimeSyncEnabled = false;
        }

        long ms = value.Value;
        if (ms < MinUnixMilliseconds || ms > MaxUnixMilliseconds)
        {
            return;
        }

        var utcDto = DateTimeOffset.FromUnixTimeMilliseconds(ms);
        ApplyUtcDateTimeOffset(utcDto, updateTimestamp: false);
    }

    private void OnDatePartsChanged()
    {
        if (_isSyncing)
        {
            return;
        }

        // 用户手动修改拆分输入框时，自动暂停实时时钟同步
        if (IsTimeSyncEnabled)
        {
            IsTimeSyncEnabled = false;
        }

        if (!DateParts.TryToDateTime(out var localDateTime))
        {
            return;
        }

        var tz = CurrentTimeZoneInfo ?? TimeZoneInfo.Local;
        var offset = tz.GetUtcOffset(localDateTime);
        var localDto = new DateTimeOffset(localDateTime, offset);
        ApplyUtcDateTimeOffset(localDto.ToUniversalTime(), updateTimestamp: true, updateDateParts: false);
    }

    private void ApplyUtcDateTimeOffset(DateTimeOffset utcDto, bool updateTimestamp, bool updateDateParts = true)
    {
        _isSyncing = true;
        try
        {
            var tz = !string.IsNullOrEmpty(SelectedTimeZoneId)
                ? TimeZoneInfo.FindSystemTimeZoneById(SelectedTimeZoneId)
                : (CurrentTimeZoneInfo ?? TimeZoneInfo.Local);

            CurrentTimeZoneInfo = tz;
            CurrentUtcDateTimeOffset = utcDto;
            IsEnableDaylightSavingTime = tz.SupportsDaylightSavingTime;

            var localDto = TimeZoneInfo.ConvertTime(utcDto, tz);
            CurrentDateTimeOffset = localDto;
            IsInDaylightSavingTime = tz.IsDaylightSavingTime(localDto);
            CurrentOffset = localDto.Offset;
            CurrentTicks = utcDto.Ticks;

            if (updateTimestamp)
            {
                SetTimestamp();
            }

            SetDateTimeOffsetFromFormatter();

            if (updateDateParts)
            {
                DateParts.SetFrom(localDto);
            }
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void SetTimestamp()
    {
        if (CurrentDateTimeOffset == null)
        {
            return;
        }
        var unixTimeMilliseconds = CurrentDateTimeOffset.Value.ToUnixTimeMilliseconds();
        CurrentTimestamp = TimestampBucketHelper.TruncateMillisecondsToMilliseconds(unixTimeMilliseconds, SelectedTimeBucket);
    }

    private void SetDateTimeOffsetFromFormatter()
    {
        if (CurrentUtcDateTimeOffset == null || CurrentTimestamp == null)
        {
            return;
        }
        //var selectTimeBucket = SelectTimeBucket;
        var formatBucketFromMilliseconds = TimeBucketFormatter.FormatBucketFromMilliseconds(
            CurrentTimestamp.Value, SelectedFormatter, SelectedTimeBucket, CurrentTimeZoneInfo);
        DisplayCurrentDateTimeOffset =  formatBucketFromMilliseconds;
        formatBucketFromMilliseconds = TimeBucketFormatter.FormatBucketFromMilliseconds(
            CurrentTimestamp.Value, SelectedFormatter, SelectedTimeBucket, TimeZoneInfo.Utc);
        DisplayCurrentUtcDateTimeOffset = formatBucketFromMilliseconds;
    }

    partial void OnCustomTimeStampChanged(string? value)
    {
        if (value == null)
        {
            return;
        }
        
    }
    
    [RelayCommand]
    public void SetLocalNow()
    {
        SelectedTimeZoneId = TimeZoneInfo.Local.Id;
        SetNow();
    }
    
    [RelayCommand]
    public async Task OnCopyInputValueAsync(Control? anchor)
    {
        if (anchor == null)
        {
            return;
        }

        var value = CurrentTimestamp == null ? "" : CurrentTimestamp.Value.ToString();
        await ClipboardUtil.CopyTextAsync(anchor, value);
    }
    
    [RelayCommand]
    public async Task OnPasteInputValueAsync(Control? anchor)
    {
        if (anchor == null)
        {
            return;
        }
        var pasteTextAsync = await ClipboardUtil.PasteTextAsync(anchor);
        if (pasteTextAsync == null)
        {
            return;
        }
        if (long.TryParse(pasteTextAsync, out var value))
        {
            CurrentTimestamp = value;
        }
    }

    private void SetNow()
    {
        if (SelectedTimeZoneId == null)
        {
            SelectedTimeZoneId = TimeZoneInfo.Local.Id;
            return;
        }

        ApplyUtcDateTimeOffset(DateTimeOffset.UtcNow, updateTimestamp: true, updateDateParts: true);
    }
}
