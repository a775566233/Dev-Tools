using System;
using DEV_TOOLS.Enum;

namespace DEV_TOOLS.Util;

public static class TimestampBucketHelper
{
    /// <summary>
    /// 将毫秒级 UTC 时间戳对齐到指定粒度的起点（默认返回秒级 Unix 时间戳；如需毫秒可乘 1000 或用重载）
    /// </summary>
    public static long TruncateMillisecondsToSeconds(
        long unixMilliseconds,
        TimeBucket bucket,
        TimeZoneInfo? zone = null)
    {
        if (bucket == TimeBucket.Millisecond)
        {
            return FloorDiv(unixMilliseconds, 1000);
        }
        TimeZoneInfo tz = zone ?? TimeZoneInfo.Utc;
        DateTimeOffset local = TimeZoneInfo.ConvertTime(
            DateTimeOffset.FromUnixTimeMilliseconds(unixMilliseconds), tz);
        DateTimeOffset bucketStartLocal = bucket switch
        {
            //TimeBucket.Millisecond => new DateTimeOffset(local.Year, 1, 1, 0, 0, 0, local.Offset),
            TimeBucket.Second => new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, local.Minute, local.Second, local.Offset),
            TimeBucket.Minute => new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, local.Offset),
            TimeBucket.Hour   => new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, 0, 0, local.Offset),
            TimeBucket.Day    => new DateTimeOffset(local.Year, local.Month, local.Day, 0, 0, 0, local.Offset),
            TimeBucket.Month  => new DateTimeOffset(local.Year, local.Month, 1, 0, 0, 0, local.Offset),
            TimeBucket.Year   => new DateTimeOffset(local.Year, 1, 1, 0, 0, 0, local.Offset),
            _ => throw new ArgumentOutOfRangeException(nameof(bucket))
        };

        return bucketStartLocal.ToUnixTimeSeconds();
    }

    public static long TruncateMillisecondsToMilliseconds(
        long unixMilliseconds,
        TimeBucket bucket,
        TimeZoneInfo? zone = null)
    {
        if (bucket == TimeBucket.Millisecond)
        {
            //return Math.FloorDiv(unixMilliseconds, 1000);
            return unixMilliseconds;
        }
        TimeZoneInfo tz = zone ?? TimeZoneInfo.Utc;
        DateTimeOffset local = TimeZoneInfo.ConvertTime(
            DateTimeOffset.FromUnixTimeMilliseconds(unixMilliseconds), tz);
        DateTimeOffset bucketStartLocal = bucket switch
        {
            TimeBucket.Second => new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, local.Minute, local.Second, local.Offset),
            TimeBucket.Minute => new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, local.Minute, 0, local.Offset),
            TimeBucket.Hour   => new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, 0, 0, local.Offset),
            TimeBucket.Day    => new DateTimeOffset(local.Year, local.Month, local.Day, 0, 0, 0, local.Offset),
            TimeBucket.Month  => new DateTimeOffset(local.Year, local.Month, 1, 0, 0, 0, local.Offset),
            TimeBucket.Year   => new DateTimeOffset(local.Year, 1, 1, 0, 0, 0, local.Offset),
            _ => throw new ArgumentOutOfRangeException(nameof(bucket))
        };

        return bucketStartLocal.ToUnixTimeMilliseconds();
    }
    
    private static long FloorDiv(long a, long b)
    {
        var q = a / b;
        var r = a % b;
        return (r != 0 && ((r < 0) != (b < 0))) ? q - 1 : q;
    }
}