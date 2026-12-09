using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Core.Util;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>表示项目只读流程中的一个 BOOT 步骤。</summary>
/// <remarks>
/// 显示序号取自步骤在流程中的位置。执行期间由进度回调更新状态与结果说明。
/// </remarks>
public sealed class ProjectFlowStep : ObservableObject
{
    private DiagnosticStatusKind _statusKind;
    public required int Sequence { get; init; }
    public required string ServiceName { get; init; }
    public required string SubService { get; init; }
    public required string Description { get; init; }
    public required string FirmwareText { get; init; }
    public string? ResultDetail { get; private set; }

    internal FlashStepKind Kind { get; init; }
    internal byte? ServiceId { get; init; }
    internal ushort? RoutineId { get; init; }
    internal bool IsMemoryErase { get; init; }
    internal string? CrcAlgorithm { get; init; }
    internal IReadOnlyList<string> CrcVariables { get; init; } = [];

    public DiagnosticStatusKind StatusKind => _statusKind;
    public bool IsExecuting => StatusKind == DiagnosticStatusKind.Running;
    public string StatusText => GetStatusText(StatusKind);

    internal static string GetStatusText(DiagnosticStatusKind kind) => kind switch
    {
        DiagnosticStatusKind.Running => "执行中",
        DiagnosticStatusKind.Success => "完成",
        DiagnosticStatusKind.Error => "失败",
        DiagnosticStatusKind.Warning => "已取消",
        _ => "待执行"
    };

    public void SetStatus(DiagnosticStatusKind kind, string? detail = null)
    {
        if (ResultDetail != detail)
        {
            ResultDetail = detail;
            OnPropertyChanged(nameof(ResultDetail));
        }
        if (SetProperty(ref _statusKind, kind, nameof(StatusKind)))
        {
            OnPropertyChanged(nameof(IsExecuting));
            OnPropertyChanged(nameof(StatusText));
        }
    }

    public static ProjectFlowStep FromConfig(FlashStepConfig step, int index)
    {
        var template = BuiltInFlowStepTemplateCatalog.FindMatchingTemplate(step);
        var service = step.Service?.Trim();
        var serviceName = template?.Category ?? (string.IsNullOrEmpty(service) ? step.StepType : service);
        if (template is not null && !string.IsNullOrEmpty(service))
        {
            serviceName = $"{template.Category}（{service}）";
        }

        FlashStepTypes.TryParse(step.StepType, out var kind);
        byte? serviceId = kind == FlashStepKind.Uds && HexUtil.TryParseByte(service, out var parsedService)
            ? parsedService : null;
        var routineId = serviceId == 0x31 ? GetRoutineId(step.Extend) : null;
        var crcVariables = RuntimeParameterExpander.GetReferencedVariables(step.Extend)
            .Where(variable => variable.EndsWith(".crc", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var firmware = (kind, template?.RequiredCrcPrefix) switch
        {
            (FlashStepKind.DownloadDriver, _) or (_, "driver") => "驱动固件",
            (FlashStepKind.DownloadApplication, _) or (_, "application") => "应用固件",
            _ => "—"
        };

        return new()
        {
            Sequence = index + 1,
            ServiceName = FormatValue(serviceName),
            SubService = FormatValue(step.SubService),
            Description = FormatValue(template?.Title ?? step.Name),
            FirmwareText = firmware,
            Kind = kind,
            ServiceId = serviceId,
            RoutineId = routineId,
            IsMemoryErase = routineId == 0xFF00
                && HexUtil.TryParseByte(step.SubService, out var routineControl) && routineControl == 0x01,
            CrcAlgorithm = step.CrcAlgorithm,
            CrcVariables = crcVariables
        };
    }

    private static ushort? GetRoutineId(IEnumerable<string> values)
    {
        // 例程 ID 必须是参数开头的两个固定字节。运行时变量生成的字节无法从预览确定。
        Span<byte> prefix = stackalloc byte[2];
        var count = 0;
        try
        {
            foreach (var value in values)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                var variableStart = value.IndexOf("${", StringComparison.Ordinal);
                var literal = variableStart < 0 ? value : value[..variableStart];
                foreach (var item in HexUtil.ParseBytes(literal.Replace(';', ',')))
                {
                    prefix[count++] = item;
                    if (count == prefix.Length)
                    {
                        return (ushort)((prefix[0] << 8) | prefix[1]);
                    }
                }
                if (variableStart >= 0)
                {
                    return null;
                }
            }
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            // 格式错误由流程校验报告，此处仅为阶段预览提取标签。
        }
        return null;
    }

    private static string FormatValue(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
}
