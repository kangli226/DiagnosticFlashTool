using DiagnosticFlashTool.Core.Diagnostics;

namespace DiagnosticFlashTool.Core.Flashing;

/// <summary>为流程节点统一处理 UDS 请求设置与响应检查。</summary>
/// <remarks>
/// 配置为 <c>functional</c> 时使用功能寻址，其余值按物理寻址处理。无效响应被归为协议类失败。
/// </remarks>
internal static class FlashStepUdsSettings
{
    public static UdsAddressing ParseAddressing(string? value)
    {
        return string.Equals(value, "functional", StringComparison.OrdinalIgnoreCase)
            ? UdsAddressing.Functional
            : UdsAddressing.Physical;
    }

    public static void EnsurePositive(UdsResponse response)
    {
        try
        {
            response.EnsurePositive();
        }
        catch (InvalidOperationException ex)
        {
            throw new FlashExecutionException(
                FlashFailureKind.Protocol,
                $"UDS 响应校验失败：{ex.Message}",
                ex);
        }
    }
}
