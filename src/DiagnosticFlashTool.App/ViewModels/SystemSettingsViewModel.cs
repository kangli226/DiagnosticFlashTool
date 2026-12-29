using System.Diagnostics;
using System.IO;
using DiagnosticFlashTool.App.Views;
using Microsoft.Win32;

namespace DiagnosticFlashTool.App.ViewModels;

public enum SettingsSection { General, CanAdapter, Configuration, Log }

internal enum ConfigurationMaintenance { Restore, Clear }

public sealed class SystemSettingsViewModel : ObservableObject
{
    public WorkspaceViewModel Workspace { get; }
    private SystemLogViewModel Log => Workspace.Log;
    private SettingsSection _selectedSection;
    private string _probeMessage = string.Empty;
    private DiagnosticStatusKind _probeKind;
    private string _configurationMessage = string.Empty;
    private DiagnosticStatusKind _configurationKind;

    internal SystemSettingsViewModel(WorkspaceViewModel workspace, Func<CancellationToken, Task> probeDevice)
    {
        Workspace = workspace;
        ProbeDeviceCommand = workspace.CreateAsyncCommand(token => ProbeDeviceAsync(probeDevice, token),
            () => CanProbeDevice && Workspace.DeviceTypes.Contains(Workspace.SelectedDeviceType));
        InitializeSystemSettingsCommands();
        workspace.CommandsChanged += RaiseCommandStates;
        workspace.DeviceTypes.CollectionChanged += (_, _) => ProbeDeviceCommand.RaiseCanExecuteChanged();
        workspace.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(Workspace.SelectedDeviceType) or nameof(Workspace.IsConnected) or "")
            {
                ProbeMessage = string.Empty;
                ProbeKind = DiagnosticStatusKind.Neutral;
                ProbeDeviceCommand.RaiseCanExecuteChanged();
            }
        };
    }

    public SettingsSection SelectedSection
    {
        get => _selectedSection;
        set => SetProperty(ref _selectedSection, value == SettingsSection.Configuration && !Workspace.CanConfigureProjects
            ? SettingsSection.General : value);
    }

    public bool CanProbeDevice => !Workspace.IsConnected && Workspace.CanEditCanAdapter;
    public AsyncRelayCommand ProbeDeviceCommand { get; }
    public string ProbeMessage { get => _probeMessage; private set => SetProperty(ref _probeMessage, value); }
    public DiagnosticStatusKind ProbeKind { get => _probeKind; private set => SetProperty(ref _probeKind, value); }
    public string ConfigurationMessage { get => _configurationMessage; private set => SetProperty(ref _configurationMessage, value); }
    public DiagnosticStatusKind ConfigurationKind { get => _configurationKind; private set => SetProperty(ref _configurationKind, value); }

    private async Task ProbeDeviceAsync(Func<CancellationToken, Task> probeDevice, CancellationToken cancellationToken)
    {
        Workspace.IsBusy = true;
        ProbeKind = DiagnosticStatusKind.Running;
        ProbeMessage = "正在检测设备…";
        try
        {
            await probeDevice(cancellationToken);
            ProbeKind = DiagnosticStatusKind.Success;
            ProbeMessage = $"{Workspace.DetectedDeviceText} · {Workspace.CanFdCapabilityText}";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ProbeKind = DiagnosticStatusKind.Neutral;
            ProbeMessage = "已取消检测";
        }
        catch (Exception ex)
        {
            Workspace.DetectedCanDeviceInfo = null;
            ProbeKind = DiagnosticStatusKind.Error;
            ProbeMessage = "检测失败，请检查设备连接和驱动";
            Log.AppendLog($"检测 CAN 设备失败，{ex.Message}");
        }
        finally
        {
            Workspace.IsBusy = false;
        }
    }

    private void RaiseCommandStates()
    {
        OnPropertyChanged(nameof(CanProbeDevice));
        ProbeDeviceCommand.RaiseCanExecuteChanged();
        ChooseApplicationDataDirectoryCommand.RaiseCanExecuteChanged();
        ChooseFlowConfigDirectoryCommand.RaiseCanExecuteChanged();
        ChooseProjectConfigFileCommand.RaiseCanExecuteChanged();
        ImportBuiltinConfigurationCommand.RaiseCanExecuteChanged();
        ClearRuntimeConfigurationCommand.RaiseCanExecuteChanged();
        OpenLogDirectoryCommand.RaiseCanExecuteChanged();
    }

    internal Task CloseAsync() => Task.WhenAll(
        ProbeDeviceCommand.CancelAndWaitAsync(),
        ImportBuiltinConfigurationCommand.CancelAndWaitAsync(),
        ClearRuntimeConfigurationCommand.CancelAndWaitAsync(),
        ChooseApplicationDataDirectoryCommand.CancelAndWaitAsync(),
        ChooseFlowConfigDirectoryCommand.CancelAndWaitAsync(),
        ChooseProjectConfigFileCommand.CancelAndWaitAsync());

    private string? BrowseFolder(string title, string currentPath)
    {
        var initialDirectory = Directory.Exists(currentPath)
            ? currentPath
            : Directory.Exists(Path.GetDirectoryName(currentPath))
                ? Path.GetDirectoryName(currentPath)
                : Workspace.Paths.DefaultApplicationDataDirectory;

        var dialog = new OpenFolderDialog
        {
            Title = title,
            InitialDirectory = initialDirectory,
            Multiselect = false
        };

        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    private async Task ChooseApplicationDataDirectoryAsync(CancellationToken cancellationToken)
    {
        var path = BrowseFolder("选择应用数据目录", Workspace.ApplicationDataDirectory);
        if (path is not null)
        {
            await ChangePathAsync(WorkspaceViewModel.ConfigurationPathKind.ApplicationDataDirectory, path, cancellationToken);
        }
    }

    private async Task ChooseFlowConfigDirectoryAsync(CancellationToken cancellationToken)
    {
        var path = BrowseFolder("选择流程配置目录", Workspace.FlowConfigDirectory);
        if (path is not null)
        {
            await ChangePathAsync(WorkspaceViewModel.ConfigurationPathKind.BootConfigDirectory, path, cancellationToken);
        }
    }

    private async Task ChooseProjectConfigFileAsync(CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(Workspace.ProjectConfigPath);
        var dialog = new OpenFileDialog
        {
            Title = "选择项目配置文件",
            Filter = "项目配置 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            InitialDirectory = Directory.Exists(directory) ? directory : Workspace.Paths.DefaultApplicationDataDirectory
        };

        if (dialog.ShowDialog() == true)
        {
            await ChangePathAsync(WorkspaceViewModel.ConfigurationPathKind.ProjectConfigFile, dialog.FileName, cancellationToken);
        }
    }

    private async Task ChangePathAsync(WorkspaceViewModel.ConfigurationPathKind kind, string path, CancellationToken cancellationToken)
    {
        ConfigurationMessage = string.Empty;
        if (await Workspace.ChangeConfigurationPathAsync(kind, path, cancellationToken))
        {
            ConfigurationKind = DiagnosticStatusKind.Success;
            ConfigurationMessage = Workspace.StatusText;
        }
        else if (Workspace.ConfigurationError is { } error)
        {
            ConfigurationKind = DiagnosticStatusKind.Error;
            ConfigurationMessage = error;
        }
    }

    public AsyncRelayCommand ImportBuiltinConfigurationCommand { get; private set; } = null!;
    public AsyncRelayCommand ClearRuntimeConfigurationCommand { get; private set; } = null!;
    public RelayCommand OpenApplicationDataDirectoryCommand { get; private set; } = null!;
    public AsyncRelayCommand ChooseApplicationDataDirectoryCommand { get; private set; } = null!;
    public RelayCommand OpenFlowConfigDirectoryCommand { get; private set; } = null!;
    public AsyncRelayCommand ChooseFlowConfigDirectoryCommand { get; private set; } = null!;
    public RelayCommand OpenProjectConfigDirectoryCommand { get; private set; } = null!;
    public AsyncRelayCommand ChooseProjectConfigFileCommand { get; private set; } = null!;
    public RelayCommand OpenLogDirectoryCommand { get; private set; } = null!;
    public RelayCommand ChooseLogFileCommand { get; private set; } = null!;
    public RelayCommand RestoreDefaultLogStorageCommand { get; private set; } = null!;

    internal Func<ConfigurationMaintenance, bool> ConfirmMaintenance { get; set; } = ConfigurationMaintenanceDialog.Confirm;

    private async Task MaintainConfigurationAsync(ConfigurationMaintenance operation, CancellationToken cancellationToken)
    {
        var restore = operation == ConfigurationMaintenance.Restore;
        var action = restore ? "恢复内置配置" : "清空运行配置";
        if (!ConfirmMaintenance(operation) || !Workspace.CanManageProjects || !Workspace.TryLeave(action))
        {
            return;
        }

        Workspace.IsBusy = true;
        ConfigurationKind = DiagnosticStatusKind.Running;
        ConfigurationMessage = $"正在{action}…";
        try
        {
            // 一旦开始写入就完成整批文件操作，避免关闭窗口在文件之间中断维护。
            await Task.Run(restore ? ImportBuiltinConfiguration : ClearRuntimeConfiguration, cancellationToken);
            await Workspace.RefreshAsync(cancellationToken);
            ConfigurationKind = restore ? DiagnosticStatusKind.Success : DiagnosticStatusKind.Warning;
            ConfigurationMessage = restore ? "已恢复内置配置" : "已清空运行配置";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            ConfigurationKind = DiagnosticStatusKind.Error;
            ConfigurationMessage = $"{action}失败，请检查配置文件和目录权限";
            Log.AppendLog($"{action}失败，{ex.Message}");
        }
        finally
        {
            Workspace.IsBusy = false;
        }
        Workspace.SetStatus(ConfigurationMessage, ConfigurationKind);
    }

    private void ImportBuiltinConfiguration()
    {
        CopyFileIfDifferent(Workspace.Paths.BuiltInProjectConfigPath, Workspace.Paths.ProjectConfigPath);
        CopyDirectoryIfDifferent(Workspace.Paths.BuiltInBootConfigDirectory, Workspace.Paths.BootConfigDirectory);
        CopyDirectoryIfDifferent(Workspace.Paths.BuiltInScriptDirectory, Workspace.Paths.ScriptDirectory);
    }

    private void ClearRuntimeConfiguration()
    {
        if (File.Exists(Workspace.Paths.ProjectConfigPath))
        {
            File.Delete(Workspace.Paths.ProjectConfigPath);
        }

        if (Directory.Exists(Workspace.Paths.BootConfigDirectory))
        {
            foreach (var file in Directory.EnumerateFiles(Workspace.Paths.BootConfigDirectory, "*.json"))
            {
                File.Delete(file);
            }
        }
    }

    private void ChooseLogFile()
    {
        var currentPath = Workspace.ResolveRuntimePath(Workspace.LogFilePath);
        var currentDirectory = Path.GetDirectoryName(currentPath);
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "选择日志文件",
            Filter = "日志文件 (*.log)|*.log|所有文件 (*.*)|*.*",
            FileName = Path.GetFileName(currentPath),
            DefaultExt = ".log",
            AddExtension = true,
            OverwritePrompt = false,
            InitialDirectory = Directory.Exists(currentDirectory)
                ? currentDirectory
                : Workspace.Paths.RootDirectory
        };

        if (dialog.ShowDialog() == true)
        {
            Workspace.LogFilePath = Workspace.ToRuntimeRelativePath(dialog.FileName);
        }
    }

    private void RestoreDefaultLogStorage()
    {
        Workspace.LogFilePath = WorkspaceViewModel.DefaultLogFilePath;
        Workspace.LogRetentionDays = WorkspaceViewModel.DefaultLogRetentionDays;
        Workspace.LogMaxFileSizeMb = WorkspaceViewModel.DefaultLogMaxFileSizeMb;
    }

    private void OpenPathLocation(string path)
    {
        try
        {
            var resolved = Workspace.ResolveRuntimePath(path);
            var directory = Directory.Exists(resolved) ? resolved : Path.GetDirectoryName(resolved);
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                MessageBox.Show("路径不存在。", "打开路径", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{directory}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Workspace.SetStatus("打开路径失败", DiagnosticStatusKind.Error);
            Log.AppendLog($"Open path failed: {ex.Message}");
        }
    }

    private static void CopyFileIfDifferent(string sourcePath, string destinationPath)
    {
        if (!File.Exists(sourcePath) || string.Equals(
                Path.GetFullPath(sourcePath),
                Path.GetFullPath(destinationPath),
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        File.Copy(sourcePath, destinationPath, true);
    }

    private static void CopyDirectoryIfDifferent(string sourceDirectory, string destinationDirectory)
    {
        if (!Directory.Exists(sourceDirectory) || string.Equals(
                Path.GetFullPath(sourceDirectory),
                Path.GetFullPath(destinationDirectory),
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        foreach (var sourceFile in Directory.EnumerateFiles(sourceDirectory, "*.*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(sourceDirectory, sourceFile);
            var destinationPath = Path.Combine(destinationDirectory, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
            File.Copy(sourceFile, destinationPath, true);
        }
    }

    private void InitializeSystemSettingsCommands()
    {
        ImportBuiltinConfigurationCommand = Workspace.CreateAsyncCommand(
            token => MaintainConfigurationAsync(ConfigurationMaintenance.Restore, token), () => Workspace.CanManageProjects);
        ClearRuntimeConfigurationCommand = Workspace.CreateAsyncCommand(
            token => MaintainConfigurationAsync(ConfigurationMaintenance.Clear, token), () => Workspace.CanManageProjects);
        OpenApplicationDataDirectoryCommand = Workspace.CreateCommand(() => OpenPathLocation(Workspace.ApplicationDataDirectory));
        ChooseApplicationDataDirectoryCommand = Workspace.CreateAsyncCommand(ChooseApplicationDataDirectoryAsync, () => Workspace.CanManageProjects);
        OpenFlowConfigDirectoryCommand = Workspace.CreateCommand(() => OpenPathLocation(Workspace.FlowConfigDirectory));
        ChooseFlowConfigDirectoryCommand = Workspace.CreateAsyncCommand(ChooseFlowConfigDirectoryAsync, () => Workspace.CanManageProjects);
        OpenProjectConfigDirectoryCommand = Workspace.CreateCommand(() => OpenPathLocation(Workspace.ProjectConfigPath));
        ChooseProjectConfigFileCommand = Workspace.CreateAsyncCommand(ChooseProjectConfigFileAsync, () => Workspace.CanManageProjects);
        OpenLogDirectoryCommand = Workspace.CreateCommand(() => OpenPathLocation(Workspace.LogFilePath), () => Workspace.IsSystemAdministrator || WorkspaceViewModel.IsFlashProjectsBuild);
        ChooseLogFileCommand = Workspace.CreateCommand(ChooseLogFile);
        RestoreDefaultLogStorageCommand = Workspace.CreateCommand(RestoreDefaultLogStorage);
    }
}
