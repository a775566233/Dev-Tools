using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace DEV_TOOLS.Models;

public partial class DateTimeParts : ObservableObject
{
    private bool _isUpdating;

    public event Action? PartsChanged;

    [ObservableProperty]
    private decimal? _year;

    [ObservableProperty]
    private decimal? _month;

    [ObservableProperty]
    private decimal? _day;

    [ObservableProperty]
    private decimal? _hour;

    [ObservableProperty]
    private decimal? _minute;

    [ObservableProperty]
    private decimal? _second;

    [ObservableProperty]
    private decimal? _millisecond;

    [ObservableProperty]
    private decimal _maxDay = 31;

    /// <summary>
    /// 从指定时间批量回填各字段，期间不触发 <see cref="PartsChanged"/>，避免循环同步。
    /// </summary>
    public void SetFrom(DateTimeOffset dateTime)
    {
        _isUpdating = true;
        try
        {
            MaxDay = DateTime.DaysInMonth(dateTime.Year, dateTime.Month);
            Year = dateTime.Year;
            Month = dateTime.Month;
            Day = dateTime.Day;
            Hour = dateTime.Hour;
            Minute = dateTime.Minute;
            Second = dateTime.Second;
            Millisecond = dateTime.Millisecond;
        }
        finally
        {
            _isUpdating = false;
        }
    }

    /// <summary>
    /// 尝试将当前拆分字段组合为本地未指定时区的 <see cref="DateTime"/>。
    /// </summary>
    public bool TryToDateTime(out DateTime dateTime)
    {
        dateTime = default;

        if (!Year.HasValue || !Month.HasValue || !Day.HasValue ||
            !Hour.HasValue || !Minute.HasValue || !Second.HasValue || !Millisecond.HasValue)
        {
            return false;
        }

        int year = (int)Math.Truncate(Year.Value);
        int month = (int)Math.Truncate(Month.Value);
        int day = (int)Math.Truncate(Day.Value);
        int hour = (int)Math.Truncate(Hour.Value);
        int minute = (int)Math.Truncate(Minute.Value);
        int second = (int)Math.Truncate(Second.Value);
        int millisecond = (int)Math.Truncate(Millisecond.Value);

        if (year is < 1 or > 9999 ||
            month is < 1 or > 12 ||
            hour is < 0 or > 23 ||
            minute is < 0 or > 59 ||
            second is < 0 or > 59 ||
            millisecond is < 0 or > 999)
        {
            return false;
        }

        int maxDay = DateTime.DaysInMonth(year, month);
        if (day < 1 || day > maxDay)
        {
            return false;
        }

        dateTime = new DateTime(year, month, day, hour, minute, second, millisecond, DateTimeKind.Unspecified);
        return true;
    }

    partial void OnYearChanged(decimal? value)
    {
        if (_isUpdating) return;
        UpdateMaxDayAndClampDay();
        PartsChanged?.Invoke();
    }

    partial void OnMonthChanged(decimal? value)
    {
        if (_isUpdating) return;
        UpdateMaxDayAndClampDay();
        PartsChanged?.Invoke();
    }

    partial void OnDayChanged(decimal? value) => NotifyPartsChanged();
    partial void OnHourChanged(decimal? value) => NotifyPartsChanged();
    partial void OnMinuteChanged(decimal? value) => NotifyPartsChanged();
    partial void OnSecondChanged(decimal? value) => NotifyPartsChanged();
    partial void OnMillisecondChanged(decimal? value) => NotifyPartsChanged();

    private void NotifyPartsChanged()
    {
        if (_isUpdating) return;
        PartsChanged?.Invoke();
    }

    private void UpdateMaxDayAndClampDay()
    {
        if (!Year.HasValue || !Month.HasValue)
        {
            return;
        }

        int year = (int)Math.Truncate(Year.Value);
        int month = (int)Math.Truncate(Month.Value);
        if (year is < 1 or > 9999 || month is < 1 or > 12)
        {
            return;
        }

        int daysInMonth = DateTime.DaysInMonth(year, month);
        MaxDay = daysInMonth;

        if (Day.HasValue && Day.Value > daysInMonth)
        {
            _isUpdating = true;
            try
            {
                Day = daysInMonth;
            }
            finally
            {
                _isUpdating = false;
            }
        }
    }
}
