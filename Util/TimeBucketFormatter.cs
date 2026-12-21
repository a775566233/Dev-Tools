using System;
using System.Globalization;
using System.Text;
using DEV_TOOLS.Enum;

namespace DEV_TOOLS.Util;

public class TimeBucketFormatter
{
    /// <summary>
    /// 根据 TimeBucket 收敛自定义日期格式字符串。
    /// 例如: ("yyyy-MM-dd HH:mm:ss.fff", TimeBucket.Second) -> "yyyy-MM-dd HH:mm:ss"
    /// </summary>
    public static string TruncateFormat(string format, TimeBucket bucket)
    {
        if (string.IsNullOrEmpty(format))
            return format;

        int maxRank = ToRank(bucket);
        var sb = new StringBuilder(format.Length);
        int i = 0;

        while (i < format.Length)
        {
            char c = format[i];

            // 1. 保留单引号字面量 '...'
            if (c == '\'')
            {
                int start = i++;
                while (i < format.Length && format[i] != '\'') i++;
                if (i < format.Length) i++;
                if (maxRank >= ToRank(TimeBucket.Year))
                    sb.Append(format, start, i - start);
                continue;
            }

            // 2. 保留反斜杠转义 \x
            if (c == '\\' && i + 1 < format.Length)
            {
                if (maxRank >= ToRank(TimeBucket.Year))
                    sb.Append(format, i, 2);
                i += 2;
                continue;
            }

            // 3. 连续相同格式符
            if (IsFormatTokenChar(c))
            {
                int start = i;
                while (i < format.Length && format[i] == c) i++;
                string token = format.Substring(start, i - start);

                TimeBucket? tokenBucket = ClassifyToken(token);
                if (tokenBucket is null || ToRank(tokenBucket.Value) <= maxRank)
                {
                    sb.Append(token);
                }
                else
                {
                    // 裁剪掉超出粒度的 token 时，顺便清理其前导常见分隔符（如 .fff、:ss、 HH:mm:ss）
                    TrimTrailingSeparators(sb);
                }
                continue;
            }

            sb.Append(c);
            i++;
        }

        // 清理末尾多余的分隔符与空白
        return sb.ToString().TrimEnd(' ', '-', '/', ':', '.', ',', 'T', 't');
    }

    /// <summary>
    /// 将毫秒时间戳对齐到指定 bucket，并按收敛后的格式输出字符串。
    /// </summary>
    public static string FormatBucketFromMilliseconds(
        long unixMilliseconds,
        string format,
        TimeBucket bucket,
        TimeZoneInfo? zone = null,
        IFormatProvider? provider = null)
    {
        TimeZoneInfo tz = zone ?? TimeZoneInfo.Utc;
        DateTimeOffset local = TimeZoneInfo.ConvertTime(
            DateTimeOffset.FromUnixTimeMilliseconds(unixMilliseconds), tz);

        DateTimeOffset truncated = bucket switch
        {
            TimeBucket.Millisecond => local,
            TimeBucket.Second      => new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, local.Minute, local.Second, local.Offset),
            TimeBucket.Minute      => new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, local.Offset),
            TimeBucket.Hour        => new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, 0, 0, local.Offset),
            TimeBucket.Day         => new DateTimeOffset(local.Year, local.Month, local.Day, 0, 0, 0, local.Offset),
            TimeBucket.Month       => new DateTimeOffset(local.Year, local.Month, 1, 0, 0, 0, local.Offset),
            TimeBucket.Year        => new DateTimeOffset(local.Year, 1, 1, 0, 0, 0, local.Offset),
            _ => throw new ArgumentOutOfRangeException(nameof(bucket))
        };

        string targetFormat = TruncateFormat(format, bucket);
        return truncated.ToString(targetFormat, provider ?? CultureInfo.InvariantCulture);
    }

    private static int ToRank(TimeBucket bucket) => bucket switch
    {
        TimeBucket.Year        => 0,
        TimeBucket.Month       => 1,
        TimeBucket.Day         => 2,
        TimeBucket.Hour        => 3,
        TimeBucket.Minute      => 4,
        TimeBucket.Second      => 5,
        TimeBucket.Millisecond => 6,
        _ => throw new ArgumentOutOfRangeException(nameof(bucket))
    };

    private static bool IsFormatTokenChar(char c) =>
        c is 'y' or 'M' or 'd' or 'H' or 'h' or 'm' or 's' or 'f' or 'F' or 't';

    private static TimeBucket? ClassifyToken(string token) => token[0] switch
    {
        'y' => TimeBucket.Year,
        'M' => TimeBucket.Month,
        'd' => token.Length <= 2 ? TimeBucket.Day : null, // ddd/dddd 是星期，不按日截断
        'H' or 'h' or 't' => TimeBucket.Hour,
        'm' => TimeBucket.Minute,
        's' => TimeBucket.Second,
        'f' or 'F' => TimeBucket.Millisecond,
        _ => null
    };

    private static void TrimTrailingSeparators(StringBuilder sb)
    {
        while (sb.Length > 0 && sb[sb.Length - 1] is '.' or ',' or ':' or '-' or '/' or ' ' or 'T' or 't')
        {
            sb.Length--;
        }
    }
}