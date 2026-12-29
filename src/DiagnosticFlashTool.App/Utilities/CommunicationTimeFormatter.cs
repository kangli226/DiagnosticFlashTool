using System.Globalization;

namespace DiagnosticFlashTool.App.Utilities;

internal static class CommunicationTimeFormatter
{
    internal static string Absolute(DateTime timestamp) =>
        timestamp.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);

    internal static string Relative(DateTime timestamp, DateTime origin)
    {
        var elapsed = timestamp - origin;
        var sign = elapsed < TimeSpan.Zero ? "-" : string.Empty;
        elapsed = elapsed.Duration();
        // 跨日的刷写记录仍按累计小时显示。
        return string.Create(CultureInfo.InvariantCulture,
            $"{sign}{(long)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}.{elapsed.Milliseconds:000}");
    }
}
