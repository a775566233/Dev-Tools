using System;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace DEV_TOOLS.Converters;

public sealed class NullableTimestampConverter : IValueConverter
{
    public static NullableTimestampConverter Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is long timestamp
            ? timestamp.ToString(CultureInfo.InvariantCulture)
            : string.Empty;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var text = value as string;
        if (string.IsNullOrWhiteSpace(text))
        {
            return new BindingNotification(
                new DataValidationException("请输入时间戳"),
                BindingErrorType.DataValidationError);
        }

        if (long.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var timestamp))
        {
            return timestamp;
        }

        return new BindingNotification(
            new DataValidationException("请输入有效的整数时间戳"),
            BindingErrorType.DataValidationError);
    }
}
