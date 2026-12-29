using System.ComponentModel;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class ProjectConfigViewModel : ObservableObject, IWorkspaceEditor
{
    public WorkspaceViewModel Workspace { get; }
    private SystemLogViewModel Log => Workspace.Log;

    internal ProjectConfigViewModel(WorkspaceViewModel workspace,
        Func<string, string, UnsavedChangesChoice> confirmLeave)
    {
        Workspace = workspace;
        ConfirmLeave = confirmLeave;
        InitializeProjectEditorCommands();
        ProjectEditor.PropertyChanged += OnProjectEditorPropertyChanged;
        workspace.ConfigurationReplacing += CloseProjectEditor;
        workspace.ProjectSelectionCommitted += () =>
        {
            if (IsEditingProject)
            {
                CloseProjectEditor();
            }
        };
        workspace.SavedFlowChanged += (_, _) => UpdateProjectEditorFirmwareRequirements();
        workspace.CommandsChanged += RaiseProjectEditorCommandStates;
    }
    private ProjectConfigEntry? _editingProject;
    private bool _isNewProjectDialogVisible;
    public ProjectEditorViewModel ProjectEditor { get; } = new();
    internal Func<string, string, UnsavedChangesChoice> ConfirmLeave { get; set; }

    public bool IsProjectEditorVisible => IsEditingProject || IsNewProjectDialogVisible;
    public bool IsNewProjectDialogVisible => _isNewProjectDialogVisible;
    public bool IsEditingProject => _editingProject is not null;
    public bool CanDeleteEditedProject => IsEditingProject && Workspace.IsSystemAdministrator;
    public RelayCommand NewProjectCommand { get; private set; } = null!;
    public RelayCommand EditProjectCommand { get; private set; } = null!;
    public RelayCommand SaveProjectEditorCommand { get; private set; } = null!;
    public RelayCommand CancelProjectEditorCommand { get; private set; } = null!;
    public RelayCommand DeleteProjectEditorCommand { get; private set; } = null!;
    public RelayCommand BrowseProjectEditorDriverCommand { get; private set; } = null!;
    public RelayCommand BrowseProjectEditorApplicationCommand { get; private set; } = null!;

    private void OpenNewProjectEditor()
    {
        ProjectEditor.Load(new ProjectConfigEntry
        {
            BootConfigFile = Workspace.BootConfigFiles.FirstOrDefault() ?? string.Empty
        });
        UpdateProjectEditorFirmwareRequirements();
        SetProjectEditorMode(null, creatingProject: true);
    }

    private void EditSelectedProject()
    {
        if (Workspace.SelectedProject is null)
        {
            return;
        }

        ProjectEditor.Load(Workspace.SelectedProject);
        UpdateProjectEditorFirmwareRequirements();
        SetProjectEditorMode(Workspace.SelectedProject);
    }

    bool IWorkspaceEditor.HasPendingChanges => IsProjectEditorVisible && ProjectEditor.HasChanges;

    bool IWorkspaceEditor.TryPrepareToLeave(string action, out Action? discardChanges)
    {
        var configName = _editingProject?.ProjectName
            ?? (string.IsNullOrWhiteSpace(ProjectEditor.ProjectName) ? "新项目" : ProjectEditor.ProjectName);
        var choice = ConfirmLeave(configName, action);
        discardChanges = choice == UnsavedChangesChoice.Discard ? CloseProjectEditor : null;
        return choice switch
        {
            UnsavedChangesChoice.Save => TrySaveProjectEditor(),
            UnsavedChangesChoice.Discard => true,
            _ => false
        };
    }

    private bool TrySaveProjectEditor()
    {
        var project = ProjectEditor.CreateProject(out var editorValidation);
        if (project is null)
        {
            Workspace.SetStatus("项目保存失败", DiagnosticStatusKind.Error);
            Log.AppendLog(editorValidation);
            return false;
        }
        // 项目表单只负责通信和文件配置，算法由独立页面维护。
        project.SeedKeyDll = _editingProject?.SeedKeyDll;
        project.AdditionalSeedKeyDlls = _editingProject?.AdditionalSeedKeyDlls;
        project.CrcAlgorithms = _editingProject?.CrcAlgorithms;
        Workspace.RefreshProjectFileStatus(project);

        var projectsToSave = Workspace.Projects.ToList();
        var editedIndex = _editingProject is null ? -1 : projectsToSave.IndexOf(_editingProject);
        if (_editingProject is not null && editedIndex < 0)
        {
            Workspace.SetStatus("项目保存失败", DiagnosticStatusKind.Error);
            Log.AppendLog("项目已被刷新，请重新打开后再保存。");
            return false;
        }

        if (editedIndex >= 0)
        {
            projectsToSave[editedIndex] = project;
        }
        else
        {
            projectsToSave.Add(project);
        }

        var validation = WorkspaceViewModel.ValidateProjects(projectsToSave);
        if (!string.IsNullOrWhiteSpace(validation))
        {
            Workspace.SetStatus("项目保存失败", DiagnosticStatusKind.Error);
            Log.AppendLog(validation);
            return false;
        }

        try
        {
            Workspace.ProjectRepository.SaveAll(projectsToSave);
        }
        catch (Exception ex)
        {
            Workspace.SetStatus("项目保存失败", DiagnosticStatusKind.Error);
            Log.AppendLog($"项目保存失败: {ex.Message}");
            return false;
        }

        if (editedIndex >= 0)
        {
            var originalProjectName = _editingProject!.ProjectName;
            if (!string.Equals(originalProjectName, project.ProjectName, StringComparison.Ordinal))
            {
                for (var index = 0; index < Log.LogEntries.Count; index++)
                {
                    var entry = Log.LogEntries[index];
                    if (string.Equals(entry.ProjectName, originalProjectName, StringComparison.OrdinalIgnoreCase))
                    {
                        Log.LogEntries[index] = entry with { ProjectName = project.ProjectName };
                    }
                }
            }
            Workspace.Projects[editedIndex] = project;
        }
        else
        {
            Workspace.Projects.Add(project);
        }

        Workspace.CommitProjectSelection(project);
        Workspace.SetStatus("项目已保存", DiagnosticStatusKind.Success);
        Log.AppendLog($"项目已保存: {project.ProjectName}");
        CloseProjectEditor();
        return true;
    }

    private void DeleteProjectEditor()
    {
        if (_editingProject is null)
        {
            return;
        }

        if (ReferenceEquals(_editingProject, Workspace.DraftProject))
        {
            Workspace.SetStatus("请先在流程配置页保存空白项目", DiagnosticStatusKind.Warning);
            return;
        }

        var index = Workspace.Projects.IndexOf(_editingProject);
        if (index < 0)
        {
            CloseProjectEditor();
            return;
        }

        var projectName = _editingProject.ProjectName;
        if (MessageBox.Show(
                $"删除后将移除项目“{projectName}”的全部项目信息，且无法恢复。是否确认删除？",
                "确认删除项目",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        var projectsToSave = Workspace.Projects.ToList();
        projectsToSave.RemoveAt(index);
        try
        {
            Workspace.ProjectRepository.SaveAll(projectsToSave);
        }
        catch (Exception ex)
        {
            Workspace.SetStatus("项目删除失败", DiagnosticStatusKind.Error);
            Log.AppendLog($"项目删除失败: {ex.Message}");
            return;
        }

        Workspace.Projects.RemoveAt(index);
        Workspace.CommitProjectSelection(Workspace.Projects.ElementAtOrDefault(Math.Clamp(index, 0, Math.Max(0, Workspace.Projects.Count - 1))));
        Workspace.SetStatus("项目已删除", DiagnosticStatusKind.Success);
        Log.AppendLog($"项目已删除: {projectName}", projectName);
        CloseProjectEditor();
    }

    internal void CloseProjectEditor() => SetProjectEditorMode(null);

    private void SetProjectEditorMode(ProjectConfigEntry? editingProject, bool creatingProject = false)
    {
        if (ReferenceEquals(_editingProject, editingProject) && _isNewProjectDialogVisible == creatingProject)
        {
            return;
        }

        _editingProject = editingProject;
        SetProperty(ref _isNewProjectDialogVisible, creatingProject, nameof(IsNewProjectDialogVisible));
        OnPropertyChanged(nameof(IsEditingProject));
        OnPropertyChanged(nameof(IsProjectEditorVisible));
        OnPropertyChanged(nameof(CanDeleteEditedProject));
        RaiseProjectEditorCommandStates();
    }

    private void UpdateProjectEditorFirmwareRequirements()
    {
        if (string.IsNullOrWhiteSpace(ProjectEditor.BootConfigFile))
        {
            ProjectEditor.SetFirmwareRequirements(false, false);
            return;
        }

        try
        {
            var bootConfig = Workspace.BootRepository.Load(ProjectEditor.BootConfigFile);
            ProjectEditor.SetFirmwareRequirements(
                WorkspaceViewModel.RequiresDownloadStep(bootConfig, FlashStepKind.DownloadDriver),
                WorkspaceViewModel.RequiresDownloadStep(bootConfig, FlashStepKind.DownloadApplication));
        }
        catch
        {
            // 配置内容损坏时无法可靠判断下载步骤，保留两个文件入口以避免保存时误清已有路径。
            ProjectEditor.SetFirmwareRequirements(true, true);
        }
    }

    private void OnProjectEditorPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(ProjectEditorViewModel.BootConfigFile))
        {
            UpdateProjectEditorFirmwareRequirements();
        }
    }

    private void RaiseProjectEditorCommandStates()
    {
        NewProjectCommand.RaiseCanExecuteChanged();
        EditProjectCommand.RaiseCanExecuteChanged();
        SaveProjectEditorCommand.RaiseCanExecuteChanged();
        CancelProjectEditorCommand.RaiseCanExecuteChanged();
        DeleteProjectEditorCommand.RaiseCanExecuteChanged();
    }

    private void InitializeProjectEditorCommands()
    {
        NewProjectCommand = Workspace.AdministratorCommand(
            OpenNewProjectEditor, () => Workspace.DraftProject is null && !IsNewProjectDialogVisible);
        EditProjectCommand = Workspace.CreateCommand(
            EditSelectedProject,
            () => Workspace.CanConfigureProjects && Workspace.CanChangeWorkspace && Workspace.DraftProject is null
                && Workspace.SelectedProject is not null && !IsNewProjectDialogVisible);
        SaveProjectEditorCommand = Workspace.CreateCommand(
            () => TrySaveProjectEditor(),
            () => Workspace.CanConfigureProjects && Workspace.CanChangeWorkspace && Workspace.DraftProject is null && IsProjectEditorVisible
                && (Workspace.IsSystemAdministrator || Workspace.IsProjectWorkspace && IsEditingProject));
        CancelProjectEditorCommand = Workspace.CreateCommand(CloseProjectEditor, () => IsProjectEditorVisible);
        DeleteProjectEditorCommand = Workspace.AdministratorCommand(
            DeleteProjectEditor,
            () => Workspace.DraftProject is null && IsEditingProject);
        BrowseProjectEditorDriverCommand = Workspace.CreateCommand(() => FlashSessionViewModel.BrowseFirmware(path => ProjectEditor.DriverFilePath = path));
        BrowseProjectEditorApplicationCommand = Workspace.CreateCommand(() => FlashSessionViewModel.BrowseFirmware(path => ProjectEditor.ApplicationFilePath = path));
    }

}
