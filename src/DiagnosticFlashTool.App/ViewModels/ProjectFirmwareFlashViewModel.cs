namespace DiagnosticFlashTool.App.ViewModels;

public sealed class ProjectFirmwareFlashViewModel : ObservableObject
{
    internal ProjectFirmwareFlashViewModel(FlashSessionViewModel session, RelayCommand navigateToCanAdapterSettings,
        RelayCommand openProjectFlashFlow, RelayCommand navigateToSystemLog)
    {
        Session = session;
        NavigateToCanAdapterSettingsCommand = navigateToCanAdapterSettings;
        OpenProjectFlashFlowCommand = openProjectFlashFlow;
        NavigateToSystemLogCommand = navigateToSystemLog;
    }

    public FlashSessionViewModel Session { get; }
    public WorkspaceViewModel Workspace => Session.Workspace;
    public SystemLogViewModel Log => Workspace.Log;
    public RelayCommand NavigateToCanAdapterSettingsCommand { get; }
    public RelayCommand OpenProjectFlashFlowCommand { get; }
    public RelayCommand NavigateToSystemLogCommand { get; }
}
