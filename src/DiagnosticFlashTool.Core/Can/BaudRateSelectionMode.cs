namespace DiagnosticFlashTool.Core.Can;

public enum BaudRateSelectionMode
{
    Auto,
    Fixed,
    Project
}

/// <summary>在波特率选择模式与配置字符串之间转换。</summary>
/// <remarks>
/// 持久化使用 <c>auto</c>、<c>fixed</c> 或 <c>project</c>。缺省值和无法识别的配置回落到自动模式。
/// </remarks>
public static class BaudRateSelectionModeExtensions
{
    public static BaudRateSelectionMode Parse(string? value)
    {
        return value?.Trim().ToLowerInvariant() switch
        {
            "fixed" => BaudRateSelectionMode.Fixed,
            "project" => BaudRateSelectionMode.Project,
            _ => BaudRateSelectionMode.Auto
        };
    }

    public static string ToConfigValue(this BaudRateSelectionMode mode) => mode switch
    {
        BaudRateSelectionMode.Fixed => "fixed",
        BaudRateSelectionMode.Project => "project",
        _ => "auto"
    };
}
