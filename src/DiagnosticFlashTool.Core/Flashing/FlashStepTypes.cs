namespace DiagnosticFlashTool.Core.Flashing;

/// <summary>刷写流程步骤的可执行类别。</summary>
public enum FlashStepKind
{
    Uds,
    DownloadDriver,
    DownloadApplication
}

/// <summary>解析 BOOT 文件中的步骤类型。</summary>
/// <remarks>
/// 空值按普通 UDS 步骤处理。下载类型忽略大小写，未知类型返回解析失败。
/// </remarks>
public static class FlashStepTypes
{
    public const string DownloadDriver = nameof(FlashStepKind.DownloadDriver);
    public const string DownloadApplication = nameof(FlashStepKind.DownloadApplication);

    public static bool TryParse(string? value, out FlashStepKind kind)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            kind = FlashStepKind.Uds;
            return true;
        }

        if (string.Equals(value, DownloadDriver, StringComparison.OrdinalIgnoreCase))
        {
            kind = FlashStepKind.DownloadDriver;
            return true;
        }

        if (string.Equals(value, DownloadApplication, StringComparison.OrdinalIgnoreCase))
        {
            kind = FlashStepKind.DownloadApplication;
            return true;
        }

        kind = FlashStepKind.Uds;
        return false;
    }

    public static bool IsDownload(string? value)
    {
        return TryParse(value, out var kind) && kind != FlashStepKind.Uds;
    }
}
