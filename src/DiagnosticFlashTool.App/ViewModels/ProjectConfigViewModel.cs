using System.ComponentModel;
using DiagnosticFlashTool.App.Utilities;
using DiagnosticFlashTool.Core.Can;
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
        ClearFiltersCommand = workspace.CreateCommand(ClearFilters);
        workspace.ConfigurationReplacing += CloseProjectEditor;
        workspace.ProjectListChanged += RefreshProjects;
        workspace.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Workspace.SelectedProject))
            {
                OnPropertyChanged(nameof(SelectedRow));
            }
            if (e.PropertyName == nameof(Workspace.FlowConfigDirectory))
            {
                OnPropertyChanged(nameof(EditorBootFilePath));
            }
            if (e.PropertyName == nameof(Workspace.NoProjectsText))
            {
                OnPropertyChanged(nameof(EmptyProjectMessage));
                OnPropertyChanged(nameof(EmptyProjectHint));
            }
        };
        workspace.ProjectSelectionCommitted += () =>
        {
            if (IsEditingProject)
            {
                CloseProjectEditor();
            }
        };
        workspace.SavedFlowChanged += (_, _) => UpdateProjectEditorFirmwareRequirements();
        workspace.CommandsChanged += RaiseProjectEditorCommandStates;
        RefreshProjects();
    }

    private ProjectListRow[] _rows = [];
    public ProjectProtocolFilter[] Filters { get; } =
        [new("全部", null), new("CAN", CanProtocol.Can), new("CAN FD", CanProtocol.CanFd)];
    public RelayCommand ClearFiltersCommand { get; }
    public IReadOnlyList<ProjectListRow> VisibleProjects { get; private set => SetProperty(ref field, value); } = [];
    public string ErrorSummary { get; private set => SetProperty(ref field, value); } = string.Empty;
    public bool NoMatches => Workspace.HasProjects && VisibleProjects.Count == 0;
    public string EmptyProjectMessage => Workspace.IsLoadingConfiguration || Workspace.ConfigurationError is not null
        ? Workspace.NoProjectsText : "暂无项目配置";
    public string EmptyProjectHint => Workspace.IsLoadingConfiguration ? string.Empty
        : Workspace.ConfigurationError is not null ? "修正配置后点击上方“刷新”。" : "点击上方“新增项目”创建第一条项目配置。";
    public bool IsProjectPageEnabled => !IsNewProjectDialogVisible;
    public string EditorBootFilePath => Workspace.GetFlowConfigFilePath(ProjectEditor.BootConfigFile);

    public int SelectedGroup
    {
        get;
        set
        {
            if (value >= 0 && value < Filters.Length && SetProperty(ref field, value))
            {
                ApplyFilters();
            }
        }
    }

    public string SearchText
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                ApplyFilters();
            }
        }
    } = string.Empty;

    public bool OnlyErrors
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                ApplyFilters();
            }
        }
    }

    public ProjectListRow? SelectedRow
    {
        get => VisibleProjects.FirstOrDefault(row => ReferenceEquals(row.Project, Workspace.SelectedProject));
        set
        {
            // 筛选隐藏当前行时表格会清空选择，工作区和未保存的表单仍属于原项目。
            if (value is not null && !ReferenceEquals(value.Project, Workspace.SelectedProject))
            {
                Workspace.SelectedProject = value.Project;
            }
        }
    }

    private void RefreshProjects()
    {
        _rows = Workspace.Projects.Select(project =>
            new ProjectListRow(project, Workspace.GetFlowConfigFilePath(project.BootConfigFile))).ToArray();
        var errors = _rows.Count(row => row.HasError);
        ErrorSummary = errors == 0 ? string.Empty
            : _rows.Any(row => row.Driver.IsInvalid || row.Application.IsInvalid)
                ? $"{errors} 个项目存在异常" : $"{errors} 个项目缺少固件文件";
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        var search = SearchText.Trim();
        var matches = _rows.Where(row => (!OnlyErrors || row.HasError)
            && (search.Length == 0 || row.Project.ProjectName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true
                || row.BootFileName.Contains(search, StringComparison.OrdinalIgnoreCase))).ToArray();
        var selected = Filters[SelectedGroup];
        foreach (var filter in Filters)
        {
            filter.Count = matches.Count(filter.Matches);
            filter.Kind = filter == selected ? null : DiagnosticStatusKind.Neutral;
        }
        VisibleProjects = selected.Protocol is null ? matches : matches.Where(selected.Matches).ToArray();
        OnPropertyChanged(nameof(NoMatches));
        OnPropertyChanged(nameof(SelectedRow));
    }

    private void ClearFilters()
    {
        SearchText = string.Empty;
        OnlyErrors = false;
        SelectedGroup = 0;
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
        if (IsEditingProject && !Workspace.TryLeave("新增项目"))
        {
            return;
        }

        ProjectEditor.Load(new ProjectConfigEntry
        {
            BootConfigFile = Workspace.BootConfigFiles.FirstOrDefault() ?? string.Empty
        });
        UpdateProjectEditorFirmwareRequirements();
        SetProjectEditorMode(null, creatingProject: true);
    }

    private void EditSelectedProject()
    {
        if (Workspace.SelectedProject is null || ReferenceEquals(_editingProject, Workspace.SelectedProject))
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
        // 保留算法管理与刷写配置中维护的字段。
        project.SeedKeyDll = _editingProject?.SeedKeyDll;
        project.AdditionalSeedKeyDlls = _editingProject?.AdditionalSeedKeyDlls;
        project.CrcAlgorithms = _editingProject?.CrcAlgorithms;
        project.P2ClientMs = _editingProject?.P2ClientMs;
        project.P2StarClientMs = _editingProject?.P2StarClientMs;
        project.TesterPresentIntervalMs = _editingProject?.TesterPresentIntervalMs;
        project.DriverSignaturePath = _editingProject?.DriverSignaturePath;
        project.ApplicationSignaturePath = _editingProject?.ApplicationSignaturePath;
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
            Workspace.ReplaceProject(editedIndex, project);
        }
        else
        {
            Workspace.Projects.Add(project);
            ClearFilters();
            Workspace.CommitProjectSelection(project);
        }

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
        OnPropertyChanged(nameof(IsProjectPageEnabled));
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
            OnPropertyChanged(nameof(EditorBootFilePath));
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

public sealed class ProjectProtocolFilter(string name, CanProtocol? protocol) : ObservableObject
{
    public string Name => name;
    public CanProtocol? Protocol => protocol;
    public int Count { get; internal set => SetProperty(ref field, value); }
    public DiagnosticStatusKind? Kind { get; internal set => SetProperty(ref field, value); }
    internal bool Matches(ProjectListRow row) => Protocol is null || row.Protocol == Protocol;
}

public sealed class ProjectListRow(ProjectConfigEntry project, string bootFilePath)
{
    public ProjectConfigEntry Project => project;
    public string BootFilePath => bootFilePath;
    public string BootFileName { get; } = FilePathDisplayFormatter.GetFileName(project.BootConfigFile);
    public CanProtocol Protocol { get; } = CanProtocolExtensions.Parse(project.CanProtocol);
    public bool HasError => Driver.IsError || Application.IsError;
    public ProjectFileStatus Driver { get; } = new(project.IsDriverFileAvailable, project.IsDriverFileError,
        project.IsDriverFileMissing, project.DriverFileStatusText);
    public ProjectFileStatus Application { get; } = new(project.IsApplicationFileAvailable, project.IsApplicationFileError,
        project.IsApplicationFileMissing, project.ApplicationFileStatusText);
}

public sealed record ProjectFileStatus(bool IsAvailable, bool IsError, bool IsMissing, string Detail)
{
    public bool IsInvalid => IsError && !IsMissing;
    public string Label => IsAvailable ? "可用" : IsMissing ? "缺失" : IsError ? "异常" : "无需";
}
