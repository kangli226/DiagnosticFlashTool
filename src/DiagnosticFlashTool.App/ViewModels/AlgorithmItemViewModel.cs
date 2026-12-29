using System.IO;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class AlgorithmItemViewModel : ObservableObject
{
    internal AlgorithmItemViewModel(AlgorithmConfigViewModel page, ProjectAlgorithm entry, string[]? references)
    {
        Entry = entry;
        HasReferences = references is { Length: > 0 };
        References = references is null ? "未确认" : HasReferences ? $"{references.Length} 处" : "未引用";
        Impact = references is null ? "无法读取 BOOT，暂不能改名或删除。"
            : HasReferences ? $"流程中有 {references.Length} 处引用" + (Editable ? "，保存会影响这些节点。" : "")
                + Environment.NewLine + string.Join(Environment.NewLine, references)
            : "当前流程未引用此算法。";
        CanDelete = Editable && references is { Length: 0 };
        EditCommand = page.Workspace.CreateCommand(() => page.Edit(this), () => page.CanSelect(this));
        DeleteCommand = page.Workspace.CreateCommand(() => page.RequestDelete(this),
            () => page.CanSelect(this) && CanDelete);
    }

    internal ProjectAlgorithm Entry { get; }
    public string Name => Entry.Name.Length > 0 ? Entry.Name : "未命名";
    public string Group => Entry.Group;
    public string Source => Entry.Source;
    public string Location => Path.GetFileName(Entry.Dll?.DllPath) ?? "";
    public string CompactDetail => $"{Group} · {Source}" + (Location.Length > 0 ? $" · {Location}" : "");
    public string State { get; private set => SetProperty(ref field, value); } = "待检查";
    public string Detail { get; private set => SetProperty(ref field, value); } = "";
    public string Platform { get; private set => SetProperty(ref field, value); } = "";
    public DiagnosticStatusKind Category { get; private set => SetProperty(ref field, value); }
    public bool HasReferences { get; }
    public string References { get; }
    public string Impact { get; }
    public bool Editable => !Entry.IsBuiltIn;
    public string EditAction => Editable ? "编辑" : "查看";
    public bool CanDelete { get; }
    public string DeleteHint => CanDelete ? "删除当前项目的配置" :
        HasReferences ? "请先在流程配置中解除引用并保存。" : "暂时无法确认流程引用。";
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }

    internal void SetResult(string? error, string platform = "")
    {
        Category = error is null ? DiagnosticStatusKind.Success : DiagnosticStatusKind.Error;
        State = error is null ? (Editable ? "检查通过" : "已注册") : "异常";
        Platform = platform;
        Detail = error ?? (Entry.Dll is null ? "已注册或参数有效。" : $"已识别为 {platform}，未执行 DLL。");
    }
}
