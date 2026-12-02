using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;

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

    public DiagnosticStatusKind StatusKind => _statusKind;
    public bool IsExecuting => StatusKind == DiagnosticStatusKind.Running;
    public string StatusText => StatusKind switch
    {
        DiagnosticStatusKind.Running => "执行中",
        DiagnosticStatusKind.Success => "完成",
        DiagnosticStatusKind.Error => "失败",
        DiagnosticStatusKind.Warning => "已取消",
        _ => "待执行"
    };

    public void SetStatus(DiagnosticStatusKind kind, string? detail = null)
    {
        ResultDetail = detail;
        OnPropertyChanged(nameof(ResultDetail));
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
            FirmwareText = firmware
        };
    }

    private static string FormatValue(string? value) => string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
}
