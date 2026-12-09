namespace DiagnosticFlashTool.App.ViewModels;

internal interface IWorkspaceEditor
{
    bool HasPendingChanges { get; }

    // 放弃操作由工作区在目标项目确认后提交，以便直接从草稿切换到目标。
    bool TryPrepareToLeave(string action, out Action? discardChanges);
}
