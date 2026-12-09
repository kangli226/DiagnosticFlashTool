namespace DiagnosticFlashTool.App.ViewModels;

public sealed class ProjectFlashFlowViewModel : ObservableObject
{
    internal ProjectFlashFlowViewModel(FlashSessionViewModel session,
        RelayCommand openProjectConfig, RelayCommand openFlowConfig, RelayCommand openFirmwareFlash)
    {
        Session = session;
        OpenActiveProjectConfigCommand = openProjectConfig;
        OpenActiveProjectFlowConfigCommand = openFlowConfig;
        OpenProjectFirmwareFlashCommand = openFirmwareFlash;
        session.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(Session.ProjectFlowSteps))
            {
                Activate();
            }
        };
    }

    public FlashSessionViewModel Session { get; }
    public WorkspaceViewModel Workspace => Session.Workspace;
    public RelayCommand OpenActiveProjectConfigCommand { get; }
    public RelayCommand OpenActiveProjectFlowConfigCommand { get; }
    public RelayCommand OpenProjectFirmwareFlashCommand { get; }

    internal void Activate() =>
        SelectedProjectFlowStep = Session.LastProjectFlashStep ?? Session.ProjectFlowSteps.FirstOrDefault();
    private ProjectFlowStep? _selectedProjectFlowStep;

    public ProjectFlowStep? SelectedProjectFlowStep
    {
        get => _selectedProjectFlowStep;
        set => SetProperty(ref _selectedProjectFlowStep, value);
    }
}
