using DiagnosticFlashTool.App.Utilities;
using DiagnosticFlashTool.Core.Firmware;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>表示项目刷写页的一项固件输入。</summary>
/// <remarks>
/// 同一行提供文件选择命令和当前校验结果。固件类型决定行标题，路径为空时显示选择提示。
/// </remarks>
public sealed record ProjectFlashFirmware(FirmwareImageKind Kind, string FilePath, RelayCommand BrowseCommand)
{
    public string Label => Kind == FirmwareImageKind.Driver ? "驱动固件" : "应用固件";
    public bool HasFile => !string.IsNullOrWhiteSpace(FilePath);
    public string FileName => HasFile ? FilePathDisplayFormatter.GetFileName(FilePath) : "请选择文件";
    public string BrowseText => HasFile ? "更改文件…" : "选择文件…";
    public DiagnosticStatusKind StatusKind { get; init; }
    public string StatusText { get; init; } = string.Empty;
    public string StatusDetail { get; init; } = string.Empty;
    public string ImageSummary => StatusKind == DiagnosticStatusKind.Success ? StatusDetail : string.Empty;
}
