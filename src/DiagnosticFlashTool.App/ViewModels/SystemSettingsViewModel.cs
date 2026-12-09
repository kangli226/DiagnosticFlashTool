using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class SystemSettingsViewModel : ObservableObject
{
    public WorkspaceViewModel Workspace { get; }
    private SystemLogViewModel Log => Workspace.Log;

    internal SystemSettingsViewModel(WorkspaceViewModel workspace)
    {
        Workspace = workspace;
        InitializeSystemSettingsCommands();
        workspace.CommandsChanged += RaiseCommandStates;
    }

    private void RaiseCommandStates()
    {
        ChooseApplicationDataDirectoryCommand.RaiseCanExecuteChanged();
        ChooseFlowConfigDirectoryCommand.RaiseCanExecuteChanged();
        ChooseProjectConfigFileCommand.RaiseCanExecuteChanged();
        ImportBuiltinConfigurationCommand.RaiseCanExecuteChanged();
        ClearRuntimeConfigurationCommand.RaiseCanExecuteChanged();
        OpenLogDirectoryCommand.RaiseCanExecuteChanged();
    }

    internal Task CloseAsync() => Task.WhenAll(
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
            await Workspace.ChangeConfigurationPathAsync(WorkspaceViewModel.ConfigurationPathKind.ApplicationDataDirectory, path, cancellationToken);
        }
    }

    private async Task ChooseFlowConfigDirectoryAsync(CancellationToken cancellationToken)
    {
        var path = BrowseFolder("选择流程配置目录", Workspace.FlowConfigDirectory);
        if (path is not null)
        {
            await Workspace.ChangeConfigurationPathAsync(WorkspaceViewModel.ConfigurationPathKind.BootConfigDirectory, path, cancellationToken);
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
            await Workspace.ChangeConfigurationPathAsync(WorkspaceViewModel.ConfigurationPathKind.ProjectConfigFile, dialog.FileName, cancellationToken);
        }
    }

    public RelayCommand ImportBuiltinConfigurationCommand { get; private set; } = null!;
    public RelayCommand ClearRuntimeConfigurationCommand { get; private set; } = null!;
    public RelayCommand OpenApplicationDataDirectoryCommand { get; private set; } = null!;
    public AsyncRelayCommand ChooseApplicationDataDirectoryCommand { get; private set; } = null!;
    public RelayCommand OpenFlowConfigDirectoryCommand { get; private set; } = null!;
    public AsyncRelayCommand ChooseFlowConfigDirectoryCommand { get; private set; } = null!;
    public RelayCommand OpenProjectConfigDirectoryCommand { get; private set; } = null!;
    public AsyncRelayCommand ChooseProjectConfigFileCommand { get; private set; } = null!;
    public RelayCommand OpenLogDirectoryCommand { get; private set; } = null!;
    public RelayCommand ChooseLogFileCommand { get; private set; } = null!;
    public RelayCommand RestoreDefaultLogStorageCommand { get; private set; } = null!;

    private void ImportBuiltinConfiguration()
    {
        if (!Workspace.TryLeave("导入内置配置"))
        {
            return;
        }

        try
        {
            CopyFileIfDifferent(Workspace.Paths.BuiltInProjectConfigPath, Workspace.Paths.ProjectConfigPath);
            CopyDirectoryIfDifferent(Workspace.Paths.BuiltInBootConfigDirectory, Workspace.Paths.BootConfigDirectory);
            CopyDirectoryIfDifferent(Workspace.Paths.BuiltInScriptDirectory, Workspace.Paths.ScriptDirectory);
            Workspace.Refresh();
            Workspace.SetStatus("内置配置已导入", DiagnosticStatusKind.Success);
        }
        catch (Exception ex)
        {
            Workspace.SetStatus("导入内置配置失败", DiagnosticStatusKind.Error);
            Log.AppendLog($"Import builtin configuration failed: {ex.Message}");
        }
    }

    private void ClearRuntimeConfiguration()
    {
        var result = MessageBox.Show(
            "将清空当前项目配置和流程配置，是否继续？",
            "清空全部配置",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        try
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

            Workspace.Refresh();
            Workspace.SetStatus("运行配置已清空", DiagnosticStatusKind.Warning);
        }
        catch (Exception ex)
        {
            Workspace.SetStatus("清空运行配置失败", DiagnosticStatusKind.Error);
            Log.AppendLog($"Clear runtime configuration failed: {ex.Message}");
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
        ImportBuiltinConfigurationCommand = Workspace.AdministratorCommand(ImportBuiltinConfiguration);
        ClearRuntimeConfigurationCommand = Workspace.AdministratorCommand(ClearRuntimeConfiguration);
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
