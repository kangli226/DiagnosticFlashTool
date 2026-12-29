using System.Windows;
using DiagnosticFlashTool.App.ViewModels;

namespace DiagnosticFlashTool.UiPreview;

public sealed partial class SettingsReviewWindow : Window
{
    private readonly SettingsReviewViewModel _review = new();

    public SettingsReviewWindow()
    {
        InitializeComponent();
        DataContext = _review;
        Loaded += ReviewLoaded;
        Closed += ReviewClosed;
    }

    private async void ReviewLoaded(object sender, RoutedEventArgs e)
    {
        await _review.Shell.InitializeAsync();
        _review.Shell.SelectedShellPage = ShellPage.SystemSettings;
    }

    private void Navigation_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ShellNavigationItemViewModel { IsSelected: false } item })
        {
            item.NavigateCommand.Execute(null);
        }
    }

    private async void ReviewClosed(object? sender, EventArgs e)
    {
        await _review.Shell.DisposeAsync();
        System.Windows.Application.Current.Shutdown();
    }
}

// 预览共用实际表单和隔离工作区。设备探测、位置选择与维护命令不接入硬件和文件系统。
internal sealed class SettingsReviewViewModel : ObservableObject
{
    private string _notice = "隔离预览 · 侧栏仅演示选中状态，设备和配置操作均为模拟";
    private string _probeMessage = string.Empty;

    public SettingsReviewViewModel()
    {
        SimulateFileCommand = new RelayCommand(() => Notice = "模拟操作完成，未打开、覆盖或删除任何文件");
        SimulateAdminCommand = new RelayCommand(() => SimulateFileCommand.Execute(null), () => Workspace.CanManageProjects);
        Workspace.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(Workspace.CanManageProjects) or "")
            {
                SimulateAdminCommand.RaiseCanExecuteChanged();
            }
            if (args.PropertyName == nameof(Workspace.SelectedDeviceType))
            {
                ProbeMessage = string.Empty;
            }
        };
        ProbeDeviceCommand = new RelayCommand(() =>
            ProbeMessage = $"模拟检测完成 · {Workspace.SelectedDeviceType} · 2 通道");
    }

    public MainViewModel Shell { get; } = new();
    public WorkspaceViewModel Workspace => Shell.Workspace;
    public string Notice { get => _notice; private set => SetProperty(ref _notice, value); }
    public string ProbeMessage { get => _probeMessage; private set => SetProperty(ref _probeMessage, value); }
    public DiagnosticStatusKind ProbeKind => DiagnosticStatusKind.Success;
    public bool CanProbeDevice => true;
    public string ConfigurationMessage => string.Empty;
    public DiagnosticStatusKind ConfigurationKind => DiagnosticStatusKind.Neutral;
    public RelayCommand ProbeDeviceCommand { get; }
    private RelayCommand SimulateFileCommand { get; }
    private RelayCommand SimulateAdminCommand { get; }
    public RelayCommand ChooseApplicationDataDirectoryCommand => SimulateAdminCommand;
    public RelayCommand OpenApplicationDataDirectoryCommand => SimulateFileCommand;
    public RelayCommand ChooseFlowConfigDirectoryCommand => SimulateAdminCommand;
    public RelayCommand OpenFlowConfigDirectoryCommand => SimulateFileCommand;
    public RelayCommand ChooseProjectConfigFileCommand => SimulateAdminCommand;
    public RelayCommand OpenProjectConfigDirectoryCommand => SimulateFileCommand;
    public RelayCommand OpenLogDirectoryCommand => SimulateAdminCommand;
    public RelayCommand ChooseLogFileCommand => SimulateFileCommand;
    public RelayCommand ImportBuiltinConfigurationCommand => SimulateAdminCommand;
    public RelayCommand ClearRuntimeConfigurationCommand => SimulateAdminCommand;
    public RelayCommand RestoreDefaultLogStorageCommand => Shell.Settings.RestoreDefaultLogStorageCommand;
}
