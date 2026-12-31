using DiagnosticFlashTool.App.Utilities;

namespace DiagnosticFlashTool.App.ViewModels;

internal sealed class ShellStatusBar(FlashSessionViewModel session, Action<string> notify)
{
    private WorkspaceViewModel Workspace => session.Workspace;

    internal string DeviceText => Workspace.IsConnected
        ? $"设备：{session.ConnectedDeviceText} / {session.ActiveProtocolText} / {Workspace.SelectedBaudRate} / 通道 {Workspace.SelectedCanChannel}"
        : "设备：未连接";

    internal string ProjectText => !Workspace.IsProjectWorkspace
        ? $"{Workspace.WorkspaceDescription} / BOOT：{FilePathDisplayFormatter.GetFileName(Workspace.SelectedBootConfig)}"
        : Workspace.SelectedProject is null ? "项目：未选择"
        : string.IsNullOrWhiteSpace(Workspace.SelectedBootConfig) ? $"项目：{Workspace.SelectedProject.ProjectName}"
        : $"项目：{Workspace.SelectedProject.ProjectName} / BOOT：{FilePathDisplayFormatter.GetFileName(Workspace.SelectedBootConfig)}";

    internal string StateText => Workspace.IsClosing ? "状态：正在退出"
        : $"状态：{(Workspace.IsLoadingConfiguration ? "正在加载配置" : session.DownloadStatusText)}";

    internal void OnWorkspaceChanged(string? propertyName)
    {
        switch (propertyName)
        {
            case nameof(Workspace.SelectedBootConfig):
                notify(nameof(MainViewModel.StatusBarProjectText));
                break;
            case "":
            case nameof(Workspace.IsConnected):
            case nameof(Workspace.SelectedDeviceType):
            case nameof(Workspace.SelectedBaudRate):
            case nameof(Workspace.SelectedCanChannel):
                notify(nameof(MainViewModel.StatusBarDeviceText));
                break;
            case nameof(Workspace.IsLoadingConfiguration):
            case nameof(Workspace.IsClosing):
                notify(nameof(MainViewModel.StatusBarStateText));
                break;
        }
    }

    internal void OnSessionChanged(string? propertyName)
    {
        switch (propertyName)
        {
            case nameof(session.DownloadStatusText):
                notify(nameof(MainViewModel.StatusBarStateText));
                break;
            case nameof(session.ConnectedDeviceText):
            case nameof(session.ActiveProtocolText):
                notify(nameof(MainViewModel.StatusBarDeviceText));
                break;
        }
    }
}
