using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Core.Util;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class FlowConfigViewModel : ObservableObject, IWorkspaceEditor
{
    public WorkspaceViewModel Workspace { get; }
    private SystemLogViewModel Log => Workspace.Log;
    private readonly BootFlowValidator _validator;
    internal Func<string, string, UnsavedChangesChoice> ConfirmLeave { get; set; }

    internal FlowConfigViewModel(WorkspaceViewModel workspace, BootFlowValidator validator,
        Func<string, string, UnsavedChangesChoice> confirmLeave)
    {
        Workspace = workspace;
        _validator = validator;
        ConfirmLeave = confirmLeave;
        AddFlowStepCommand = Workspace.CreateCommand(() => OpenFlowStepTemplateDialog(isReplacing: false), () => CanEditNodes);
        ReplaceFlowStepTemplateCommand = Workspace.CreateCommand(
            () => OpenFlowStepTemplateDialog(isReplacing: true), CanEditSelectedFlowStep);
        ConfirmAddFlowStepCommand = Workspace.CreateCommand(ConfirmSelectedFlowStepTemplate,
            () => CanEditNodes && IsAddFlowStepDialogVisible && SelectedFlowStepTemplate is not null
                && (!_isReplacingFlowStepTemplate || SelectedFlowStep is not null));
        CancelAddFlowStepCommand = Workspace.CreateCommand(CloseAddFlowStepDialog, () => IsAddFlowStepDialogVisible);
        DeleteFlowStepCommand = Workspace.CreateCommand(DeleteSelectedFlowStep, CanEditSelectedFlowStep);
        MoveFlowStepUpCommand = Workspace.CreateCommand(() => MoveSelectedFlowStep(-1),
            () => CanEditSelectedFlowStep() && SelectedFlowStep != FlowRows.FirstOrDefault());
        MoveFlowStepDownCommand = Workspace.CreateCommand(() => MoveSelectedFlowStep(1),
            () => CanEditSelectedFlowStep() && SelectedFlowStep != FlowRows.LastOrDefault());

        InitializeFlowCommands();
        workspace.SelectedFlowLoaded += LoadFlow;
        workspace.ConfigurationReplacing += CloseDialogs;
        workspace.CommandsChanged += RaiseCommandStates;
        workspace.BootConfigFiles.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasBootConfigTemplates));
        workspace.ProjectAlgorithmsChanged += () =>
        {
            RefreshFlowAlgorithmOptions();
            if (_loadedFlowConfig is not null)
            {
                ValidateFlowConfig();
            }
        };
    }

    internal void CloseDialogs()
    {
        CloseNewFlowProjectDialog();
        CloseAddFlowStepDialog();
    }

    internal void Activate(bool workspaceChanged)
    {
        if (workspaceChanged)
        {
            Workspace.ReloadSelectedFlow();
        }
    }
    private FlowStepEditorRow? _selectedFlowStep;
    private FlowStepTemplate? _selectedFlowStepTemplate;
    private bool _isAddFlowStepDialogVisible;
    private bool _isReplacingFlowStepTemplate;

    public ObservableCollection<FlowStepEditorRow> FlowRows { get; } = [];
    public IReadOnlyList<FlowStepTemplate> FlowStepTemplates { get; } = FlowStepTemplate.BuiltIn;
    public ObservableCollection<string> FlowSecurityAlgorithmOptions { get; } = [string.Empty, "AES128_OneFunc"];
    public ObservableCollection<string> FlowCrcAlgorithmOptions { get; } = [string.Empty, "CRC16_DNP", "CRC32"];

    public RelayCommand AddFlowStepCommand { get; }
    public RelayCommand ReplaceFlowStepTemplateCommand { get; }
    public RelayCommand ConfirmAddFlowStepCommand { get; }
    public RelayCommand CancelAddFlowStepCommand { get; }
    public RelayCommand DeleteFlowStepCommand { get; }
    public RelayCommand MoveFlowStepUpCommand { get; }
    public RelayCommand MoveFlowStepDownCommand { get; }

    public FlowStepEditorRow? SelectedFlowStep
    {
        get => _selectedFlowStep;
        set
        {
            if (SetProperty(ref _selectedFlowStep, value))
            {
                RaiseSelectedStepCommandStates();
            }
        }
    }

    public FlowStepTemplate? SelectedFlowStepTemplate
    {
        get => _selectedFlowStepTemplate;
        set
        {
            if (SetProperty(ref _selectedFlowStepTemplate, value))
            {
                ConfirmAddFlowStepCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsAddFlowStepDialogVisible
    {
        get => _isAddFlowStepDialogVisible;
        private set
        {
            if (SetProperty(ref _isAddFlowStepDialogVisible, value))
            {
                ConfirmAddFlowStepCommand.RaiseCanExecuteChanged();
                CancelAddFlowStepCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string FlowStepTemplateDialogTitle => _isReplacingFlowStepTemplate
        ? "更换节点模板"
        : "添加流程节点";

    public string FlowStepTemplateDialogDescription => _isReplacingFlowStepTemplate
        ? "替换模板固定字段，并保留兼容的下载块大小或安全算法参数"
        : "从内置模板添加节点，固定协议字段不可自定义";

    public string FlowStepTemplateDialogConfirmText => _isReplacingFlowStepTemplate ? "更换" : "添加";

    private void RaiseSelectedStepCommandStates()
    {
        ReplaceFlowStepTemplateCommand.RaiseCanExecuteChanged();
        ConfirmAddFlowStepCommand.RaiseCanExecuteChanged();
        DeleteFlowStepCommand.RaiseCanExecuteChanged();
        MoveFlowStepUpCommand.RaiseCanExecuteChanged();
        MoveFlowStepDownCommand.RaiseCanExecuteChanged();
    }

    private bool CanEditSelectedFlowStep() => CanEditNodes && SelectedFlowStep is not null;

    private void OpenFlowStepTemplateDialog(bool isReplacing)
    {
        SetFlowStepTemplateDialogMode(isReplacing);
        SelectedFlowStepTemplate = null;
        IsAddFlowStepDialogVisible = true;
    }

    private void ConfirmSelectedFlowStepTemplate()
    {
        if (SelectedFlowStepTemplate is not { } template)
        {
            return;
        }

        if (_isReplacingFlowStepTemplate)
        {
            if (SelectedFlowStep is not { } step)
            {
                return;
            }

            step.ApplyTemplate(template.Definition, preserveCompatibleValues: true);
        }
        else
        {
            var nextId = FlowRows.Count == 0 ? 1 : FlowRows.Max(row => row.Id) + 1;
            var row = template.CreateRow(nextId);
            FlowRows.Add(row);
            SelectedFlowStep = row;
        }

        CloseAddFlowStepDialog();
        RefreshFlowAlgorithmOptions();
        ValidateFlowConfig();
    }

    internal void CloseAddFlowStepDialog()
    {
        IsAddFlowStepDialogVisible = false;
        SelectedFlowStepTemplate = null;
        SetFlowStepTemplateDialogMode(false);
    }

    private void SetFlowStepTemplateDialogMode(bool isReplacing)
    {
        if (_isReplacingFlowStepTemplate == isReplacing)
        {
            return;
        }

        _isReplacingFlowStepTemplate = isReplacing;
        OnPropertyChanged(nameof(FlowStepTemplateDialogTitle));
        OnPropertyChanged(nameof(FlowStepTemplateDialogDescription));
        OnPropertyChanged(nameof(FlowStepTemplateDialogConfirmText));
        ConfirmAddFlowStepCommand.RaiseCanExecuteChanged();
    }

    private void DeleteSelectedFlowStep()
    {
        if (SelectedFlowStep is not { } step)
        {
            return;
        }

        var index = FlowRows.IndexOf(step);
        FlowRows.Remove(step);
        SelectedFlowStep = FlowRows.ElementAtOrDefault(Math.Clamp(index, 0, Math.Max(0, FlowRows.Count - 1)));
        RefreshFlowAlgorithmOptions();
        ValidateFlowConfig();
    }

    private void MoveSelectedFlowStep(int delta)
    {
        if (SelectedFlowStep is not { } step)
        {
            return;
        }

        var index = FlowRows.IndexOf(step);
        var target = index + delta;
        if (index >= 0 && target >= 0 && target < FlowRows.Count)
        {
            MoveFlowStepToIndex(step, target);
        }
    }

    internal void MoveFlowStepToIndex(FlowStepEditorRow step, int targetIndex)
    {
        // 拖放直接调用此方法，与工具栏使用同一个编辑权限判断。
        if (!CanEditNodes)
        {
            return;
        }

        var sourceIndex = FlowRows.IndexOf(step);
        if (sourceIndex < 0)
        {
            return;
        }

        var boundedTargetIndex = Math.Clamp(targetIndex, 0, FlowRows.Count - 1);
        if (sourceIndex == boundedTargetIndex)
        {
            return;
        }

        FlowRows.Move(sourceIndex, boundedTargetIndex);
        for (var i = 0; i < FlowRows.Count; i++)
        {
            FlowRows[i].Id = i + 1;
        }

        SelectedFlowStep = step;
        ValidateFlowConfig();
    }
    private BootConfig? _loadedFlowConfig;
    private string? _flowBaselineFingerprint;
    private bool _isNewFlowProjectDialogVisible;
    private bool _createFlowProjectFromTemplate = true;
    private bool _hasFlowValidationResult;
    private int? _currentExecutingStepId;
    private string _newFlowProjectName = string.Empty;
    private string? _selectedFlowProjectTemplate;
    private string _newFlowProjectValidationText = string.Empty;

    public bool IsNewFlowProjectDialogVisible
    {
        get => _isNewFlowProjectDialogVisible;
        private set
        {
            if (SetProperty(ref _isNewFlowProjectDialogVisible, value))
            {
                ConfirmNewFlowProjectCommand.RaiseCanExecuteChanged();
                CancelNewFlowProjectCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string NewFlowProjectName
    {
        get => _newFlowProjectName;
        set
        {
            if (SetProperty(ref _newFlowProjectName, value))
            {
                NewFlowProjectValidationText = string.Empty;
                ConfirmNewFlowProjectCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool CreateFlowProjectFromTemplate
    {
        get => _createFlowProjectFromTemplate;
        set
        {
            if (SetProperty(ref _createFlowProjectFromTemplate, value))
            {
                OnPropertyChanged(nameof(CreateBlankFlowProject));
                NewFlowProjectValidationText = string.Empty;
                ConfirmNewFlowProjectCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool CreateBlankFlowProject
    {
        get => !CreateFlowProjectFromTemplate;
        set
        {
            if (value)
            {
                CreateFlowProjectFromTemplate = false;
            }
        }
    }

    public string? SelectedFlowProjectTemplate
    {
        get => _selectedFlowProjectTemplate;
        set
        {
            if (SetProperty(ref _selectedFlowProjectTemplate, value))
            {
                NewFlowProjectValidationText = string.Empty;
                ConfirmNewFlowProjectCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string NewFlowProjectValidationText
    {
        get => _newFlowProjectValidationText;
        private set => SetProperty(ref _newFlowProjectValidationText, value);
    }

    public bool HasBootConfigTemplates => Workspace.BootConfigFiles.Count > 0;

    public ObservableCollection<FlowValidationLine> FlowValidationLines { get; } = [];

    public int FlowValidationErrorCount => FlowValidationLines.Count(line => line.IsError);

    public int FlowValidationWarningCount => FlowValidationLines.Count(line => line.IsWarning);

    public DiagnosticStatusKind FlowValidationStateKind => !_hasFlowValidationResult
        ? DiagnosticStatusKind.Neutral
        : FlowValidationErrorCount > 0
            ? DiagnosticStatusKind.Error
            : FlowValidationWarningCount > 0 ? DiagnosticStatusKind.Warning : DiagnosticStatusKind.Success;

    public string FlowValidationStatusText => !_hasFlowValidationResult
        ? "尚未校验"
        : FlowValidationErrorCount > 0
            ? $"{FlowValidationErrorCount} 项错误"
            : FlowValidationWarningCount > 0 ? $"{FlowValidationWarningCount} 项提示" : "校验通过";

    public bool ShowAlgorithmParameters => FlowRows.Any(row =>
        row.IsSecurityAlgorithmStep || !string.IsNullOrWhiteSpace(row.AlgorithmParamsText));

    public string EmptyFlowTitle => !Workspace.HasSelectedProject ? "未选择项目"
        : _loadedFlowConfig is null ? "未能加载 BOOT 配置" : "当前流程没有节点";
    public string EmptyFlowHint => !Workspace.HasSelectedProject ? "请选择项目或点击“新建配置”。"
        : _loadedFlowConfig is null ? "请检查项目的 BOOT 配置后重新加载。" : "点击“添加节点”从模板添加流程节点。";

    public bool CanEditNodes => CanEditFlow && _loadedFlowConfig is not null;
    private bool CanEditFlow => Workspace.IsSystemAdministrator && Workspace.IsUdsWorkspace && Workspace.CanChangeWorkspace;

    private RelayCommand FlowEditorCommand(Action execute, Func<bool>? canExecute = null) =>
        Workspace.CreateCommand(execute, () => CanEditFlow && (canExecute?.Invoke() ?? true));
    public RelayCommand LoadFlowCommand { get; private set; } = null!;
    public RelayCommand SaveFlowCommand { get; private set; } = null!;
    public RelayCommand ValidateFlowCommand { get; private set; } = null!;
    public RelayCommand NewFlowCommand { get; private set; } = null!;
    public RelayCommand ConfirmNewFlowProjectCommand { get; private set; } = null!;
    public RelayCommand CancelNewFlowProjectCommand { get; private set; } = null!;

    private void ReloadFlowFromSelected()
    {
        if (!ConfirmUnsavedFlowChanges("重新加载当前配置"))
        {
            return;
        }

        Workspace.ReloadSelectedFlow();
    }

    private void LoadFlow(WorkspaceViewModel.BootConfigReadResult result)
    {
        CloseAddFlowStepDialog();
        FlowRows.Clear();
        SelectedFlowStep = null;
        _flowBaselineFingerprint = null;
        _loadedFlowConfig = result.Config;
        OnPropertyChanged(nameof(EmptyFlowTitle));
        OnPropertyChanged(nameof(EmptyFlowHint));
        RaiseCommandStates();

        if (result.Config is { } config)
        {
            PopulateFlowRows(config);
            var source = Workspace.IsProjectFlowDraft ? "draft" : Workspace.SelectedBootConfig;
            var displaySource = Workspace.IsProjectFlowDraft ? "草稿" : source;
            Log.AppendLog($"Flow loaded: {source}, steps={FlowRows.Count}",
                Workspace.SelectedProject?.ProjectName, $"已加载流程 {displaySource}（{FlowRows.Count} 步）");
            return;
        }

        RefreshFlowAlgorithmOptions();
        MarkFlowAsBaseline();
        if (result.Error is { } error)
        {
            var message = error is FileNotFoundException
                ? "找不到 BOOT 配置文件，请检查项目的配置路径。"
                : "无法读取 BOOT 配置，请检查 JSON 格式和文件访问权限。";
            ApplyFlowValidationResult([new(FlashFlowIssueKind.Error, 0, message)]);
            Log.AppendLog($"Flow load failed: {error.Message}");
        }
        else
        {
            SetFlowValidationNotice(Workspace.SelectedProject is null ? "未选择项目。" : "请选择 BOOT 配置文件。");
        }
    }

    private void RaiseCommandStates()
    {
        OnPropertyChanged(nameof(CanEditNodes));
        LoadFlowCommand.RaiseCanExecuteChanged();
        SaveFlowCommand.RaiseCanExecuteChanged();
        ValidateFlowCommand.RaiseCanExecuteChanged();
        NewFlowCommand.RaiseCanExecuteChanged();
        ConfirmNewFlowProjectCommand.RaiseCanExecuteChanged();
        CancelNewFlowProjectCommand.RaiseCanExecuteChanged();
        AddFlowStepCommand.RaiseCanExecuteChanged();
        RaiseSelectedStepCommandStates();
    }

    private void SaveFlowConfig() => TrySaveFlowConfig();

    private bool TrySaveFlowConfig()
    {
        if (string.IsNullOrWhiteSpace(Workspace.SelectedBootConfig))
        {
            Workspace.SetStatus("当前配置没有可保存的 BOOT 文件", DiagnosticStatusKind.Warning);
            return false;
        }

        if (!ValidateFlowConfig())
        {
            Workspace.SetStatus("流程校验失败，请检查校验结果", DiagnosticStatusKind.Error);
            return false;
        }

        try
        {
            var isDraft = Workspace.IsProjectFlowDraft;
            var previousConfig = _loadedFlowConfig
                ?? (isDraft
                    ? Workspace.DraftBootConfig ?? throw new InvalidOperationException("配置草稿不存在。")
                    : Workspace.BootRepository.Load(Workspace.SelectedBootConfig));

            // 保存成功后再替换执行预览，避免写入失败时以内存草稿校验固件或启动刷写。
            var config = new BootConfig
            {
                Name = string.IsNullOrWhiteSpace(previousConfig.Name)
                    ? Path.GetFileNameWithoutExtension(Workspace.SelectedBootConfig)
                    : previousConfig.Name,
                Scripts = previousConfig.Scripts,
                ExtensionData = previousConfig.ExtensionData,
                Flow = FlowRows.OrderBy(row => row.Id).Select(row => row.ToConfig()).ToList()
            };

            if (isDraft)
            {
                PersistDraftFlowProject(config);
            }
            else
            {
                Workspace.BootRepository.Save(Workspace.SelectedBootConfig, config);
            }

            _loadedFlowConfig = config;
            MarkFlowAsBaseline();
            Workspace.RefreshProjectFileStatuses();
            Workspace.UpdateSavedFlow(config);
            Workspace.SetStatus(isDraft ? "配置已保存" : "流程已保存", DiagnosticStatusKind.Success);
            Log.AppendLog($"Flow saved: {Workspace.SelectedBootConfig}, steps={FlowRows.Count}");
            return true;
        }
        catch (Exception ex)
        {
            Workspace.SetStatus("流程保存失败", DiagnosticStatusKind.Error);
            Log.AppendLog($"Flow save failed: {ex.Message}");
            return false;
        }
    }

    private void PopulateFlowRows(BootConfig config)
    {
        foreach (var step in config.Flow.OrderBy(step => step.Id))
        {
            FlowRows.Add(FlowStepEditorRow.FromConfig(step));
        }

        SelectedFlowStep = FlowRows.FirstOrDefault();
        RefreshFlowAlgorithmOptions();
        ValidateFlowConfig();
        MarkFlowAsBaseline();
    }

    private void MarkFlowAsBaseline()
    {
        _flowBaselineFingerprint = CreateFlowFingerprint();
    }

    private string CreateFlowFingerprint() => JsonSerializer.Serialize(
        FlowRows.OrderBy(row => row.Id).Select(row => row.ToConfig()).ToList());

    private bool HasUnsavedFlowChanges()
    {
        if (Workspace.ActiveFlashConfiguration is null)
        {
            return false;
        }

        if (Workspace.IsProjectFlowDraft)
        {
            return true;
        }

        return _flowBaselineFingerprint is not null
            && !string.Equals(_flowBaselineFingerprint, CreateFlowFingerprint(), StringComparison.Ordinal);
    }

    private void OpenNewFlowProjectDialog()
    {
        if (!ConfirmUnsavedFlowChanges("新建配置"))
        {
            return;
        }

        CloseAddFlowStepDialog();
        NewFlowProjectName = string.Empty;
        SelectedFlowProjectTemplate = Workspace.BootConfigFiles.FirstOrDefault();
        CreateFlowProjectFromTemplate = SelectedFlowProjectTemplate is not null;
        NewFlowProjectValidationText = string.Empty;
        OnPropertyChanged(nameof(HasBootConfigTemplates));
        IsNewFlowProjectDialogVisible = true;
    }

    private void DiscardDraftFlowProject()
    {
        if (Workspace.DraftProject is not { } draft)
        {
            return;
        }

        var index = Workspace.Projects.IndexOf(draft);
        Workspace.DraftProject = null;
        Workspace.DraftBootConfig = null;
        if (ReferenceEquals(Workspace.SelectedProject, draft))
        {
            var fallback = Workspace.Projects.ElementAtOrDefault(index + 1)
                ?? Workspace.Projects.ElementAtOrDefault(index - 1);
            Workspace.CommitProjectSelection(fallback);
        }
        if (index >= 0)
        {
            Workspace.Projects.RemoveAt(index);
        }

        Workspace.RaiseCommandStates();
        Log.AppendLog($"Flow configuration draft discarded: {draft.ProjectName}");
    }

    bool IWorkspaceEditor.HasPendingChanges => HasUnsavedFlowChanges();

    bool IWorkspaceEditor.TryPrepareToLeave(string action, out Action? discardChanges) =>
        TryPrepareToLeave(action, out discardChanges);

    private bool ConfirmUnsavedFlowChanges(string action)
    {
        if (!TryPrepareToLeave(action, out var discardChanges))
        {
            return false;
        }
        discardChanges?.Invoke();
        return true;
    }

    private bool TryPrepareToLeave(string action, out Action? discardChanges)
    {
        discardChanges = null;
        if (!HasUnsavedFlowChanges())
        {
            return true;
        }

        var configName = Workspace.ActiveFlashConfiguration?.ProjectName ?? Workspace.SelectedBootConfig ?? "当前配置";
        var choice = ConfirmLeave(configName, action);
        if (choice == UnsavedChangesChoice.Cancel)
        {
            return false;
        }

        if (choice == UnsavedChangesChoice.Save)
        {
            return TrySaveFlowConfig();
        }

        if (Workspace.IsProjectFlowDraft)
        {
            discardChanges = DiscardDraftFlowProject;
        }
        else
        {
            var project = Workspace.SelectedProject;
            discardChanges = () =>
            {
                if (ReferenceEquals(Workspace.SelectedProject, project))
                {
                    Workspace.ReloadSelectedFlow();
                }
            };
        }

        return true;
    }

    private void CloseNewFlowProjectDialog()
    {
        IsNewFlowProjectDialogVisible = false;
        NewFlowProjectName = string.Empty;
        SelectedFlowProjectTemplate = null;
        NewFlowProjectValidationText = string.Empty;
    }

    private void ConfirmNewFlowProject()
    {
        var projectName = NewFlowProjectName.Trim();
        var configFileName = $"{projectName}.json";
        var validation = ValidateNewFlowProject(projectName, configFileName);
        if (!string.IsNullOrWhiteSpace(validation))
        {
            NewFlowProjectValidationText = validation;
            return;
        }

        try
        {
            var project = CreateFlowProjectEntry(projectName, configFileName);
            var templateSource = CreateFlowProjectFromTemplate
                ? SelectedFlowProjectTemplate!
                : null;
            var config = templateSource is null
                ? new BootConfig()
                : Workspace.BootRepository.Load(templateSource);
            config.Name = projectName;
            project.RefreshFirmwareFileStatuses(config, Workspace.FirmwareLoader);

            Workspace.DraftProject = project;
            Workspace.DraftBootConfig = config;
            Workspace.Projects.Add(project);
            Workspace.CommitProjectSelection(project);
            Workspace.SetStatus("已创建配置草稿，保存后写入文件", DiagnosticStatusKind.Neutral);
            Log.AppendLog(templateSource is null
                ? $"Blank flow configuration draft created: {projectName}"
                : $"Flow configuration draft created: {projectName}, source={templateSource}");

            CloseNewFlowProjectDialog();
            Workspace.RaiseCommandStates();
        }
        catch (Exception ex)
        {
            NewFlowProjectValidationText = ex.Message;
            Workspace.SetStatus("新建配置失败", DiagnosticStatusKind.Error);
            Log.AppendLog($"Flow configuration creation failed: {ex.Message}");
        }
    }

    private string ValidateNewFlowProject(string projectName, string configFileName)
    {
        if (string.IsNullOrWhiteSpace(projectName))
        {
            return "配置名称不能为空。";
        }

        if (projectName is "." or ".."
            || projectName.EndsWith('.')
            || projectName.EndsWith(' ')
            || projectName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return "配置名称包含不能用于文件名的字符。";
        }

        if (Workspace.Projects.Any(project => string.Equals(
                project.ProjectName,
                projectName,
                StringComparison.OrdinalIgnoreCase)))
        {
            return $"配置“{projectName}”已存在。";
        }

        var targetPath = Path.Combine(Workspace.FlowConfigDirectory, configFileName);
        if (File.Exists(targetPath)
            || Workspace.Projects.Any(project => Workspace.BootConfigReferencesSameFile(project.BootConfigFile, configFileName)))
        {
            return $"配置文件“{configFileName}”已被使用。";
        }

        if (CreateFlowProjectFromTemplate && string.IsNullOrWhiteSpace(SelectedFlowProjectTemplate))
        {
            return "请选择一个已有 BOOT 配置。";
        }

        return string.Empty;
    }

    private ProjectConfigEntry CreateFlowProjectEntry(string projectName, string configFileName)
    {
        return new ProjectConfigEntry
        {
            ProjectName = projectName,
            CanProtocol = "CAN",
            BaudRate = "500K",
            PhysicalRequestId = "0x18DA5535",
            FunctionalRequestId = "0x18DA55FF",
            ResponseAddressId = "0x18DA3555",
            BootConfigFile = configFileName
        };
    }

    private void PersistDraftFlowProject(BootConfig config)
    {
        if (Workspace.DraftProject is null || !ReferenceEquals(Workspace.SelectedProject, Workspace.DraftProject))
        {
            throw new InvalidOperationException("当前配置不是未保存草稿。");
        }

        var draftProject = Workspace.DraftProject;
        var validation = WorkspaceViewModel.ValidateProjects(Workspace.Projects);
        if (!string.IsNullOrWhiteSpace(validation))
        {
            throw new InvalidOperationException(validation);
        }

        Workspace.SaveNewBootConfigAndProjects(draftProject.BootConfigFile, config);
        Workspace.AddBootConfigFile(draftProject.BootConfigFile);
        Workspace.DraftProject = null;
        Workspace.DraftBootConfig = null;
        Workspace.RaiseCommandStates();
    }

    private readonly HashSet<FlowStepEditorRow> _observedRows = [];

    private void OnFlowRowsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var row in _observedRows)
            {
                row.PropertyChanged -= OnFlowRowChanged;
            }
            _observedRows.Clear();
        }
        if (e.OldItems is not null)
        {
            foreach (FlowStepEditorRow row in e.OldItems)
            {
                row.PropertyChanged -= OnFlowRowChanged;
                _observedRows.Remove(row);
            }
        }
        if (e.NewItems is not null)
        {
            foreach (FlowStepEditorRow row in e.NewItems)
            {
                row.PropertyChanged += OnFlowRowChanged;
                _observedRows.Add(row);
            }
        }

        InvalidateValidation();
        OnPropertyChanged(nameof(ShowAlgorithmParameters));
        SaveFlowCommand.RaiseCanExecuteChanged();
        RaiseSelectedStepCommandStates();
    }

    private void OnFlowRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FlowStepEditorRow.IsExecuting))
        {
            return;
        }

        if (e.PropertyName is nameof(FlowStepEditorRow.IsSecurityAlgorithmStep) or nameof(FlowStepEditorRow.AlgorithmParamsText))
        {
            OnPropertyChanged(nameof(ShowAlgorithmParameters));
        }
        InvalidateValidation();
    }

    private void InvalidateValidation()
    {
        // 输入期间只撤下旧结果。校验和保存命令再检查完整草稿。
        if (_hasFlowValidationResult)
        {
            _hasFlowValidationResult = false;
            FlowValidationLines.Clear();
            RaiseFlowValidationChanged();
        }
    }

    private bool ValidateFlowConfig()
    {
        List<FlashFlowIssue> issues = [];
        var rows = FlowRows;
        if (rows.Count == 0)
        {
            issues.Add(new(FlashFlowIssueKind.Error, 0, "流程中未配置节点。"));
        }

        issues.AddRange(rows.GroupBy(row => row.Id)
            .Where(group => group.Count() > 1)
            .Select(group => new FlashFlowIssue(FlashFlowIssueKind.Error, 0, $"流程节点 ID 重复：{group.Key}")));

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.Name))
            {
                issues.Add(new(FlashFlowIssueKind.Error, row.Id, "名称不能为空。"));
            }

            var isDownload = FlashStepTypes.IsDownload(row.StepType);
            if (!isDownload && string.IsNullOrWhiteSpace(row.Service))
            {
                issues.Add(new(FlashFlowIssueKind.Error, row.Id, "服务不能为空。"));
            }

            if (!string.IsNullOrWhiteSpace(row.Service) && !HexUtil.TryParseByte(row.Service, out _))
            {
                issues.Add(new(FlashFlowIssueKind.Error, row.Id, "服务必须是单字节十六进制值。"));
            }

            if (!string.IsNullOrWhiteSpace(row.SubService) && !HexUtil.TryParseByte(row.SubService, out _))
            {
                issues.Add(new(FlashFlowIssueKind.Error, row.Id, "子服务必须是单字节十六进制值。"));
            }
        }

        // 与刷写执行沿用同一套流程校验规则，保留节点编号用于定位问题。
        if (rows.Count > 0)
        {
            var draft = new BootConfig
            {
                Name = Workspace.SelectedBootConfig ?? string.Empty,
                Flow = rows.OrderBy(row => row.Id).Select(row => row.ToConfig()).ToList()
            };

            issues.AddRange(_validator.ValidateAppFlow(draft, Workspace.SelectedProject, out _));
        }

        ApplyFlowValidationResult(issues);
        return FlowValidationErrorCount == 0;
    }

    private void SetFlowValidationNotice(string message)
    {
        _hasFlowValidationResult = false;
        FlowValidationLines.Clear();
        FlowValidationLines.Add(new FlowValidationLine(FlowValidationSeverity.Info, message));
        RaiseFlowValidationChanged();
    }

    private void ApplyFlowValidationResult(IEnumerable<FlashFlowIssue> issues)
    {
        _hasFlowValidationResult = true;
        FlowValidationLines.Clear();
        var rows = FlowRows.ToLookup(row => row.Id);
        foreach (var issue in issues.OrderByDescending(issue => issue.Kind == FlashFlowIssueKind.Error)
                     .ThenBy(issue => issue.StepId))
        {
            var severity = issue.Kind == FlashFlowIssueKind.Error ? FlowValidationSeverity.Error : FlowValidationSeverity.Warning;
            // ID 重复时无法唯一定位，避免误指向第一个同号节点。
            var matches = rows[issue.StepId];
            var name = matches.Count() == 1 ? matches.First().Name : null;
            FlowValidationLines.Add(new FlowValidationLine(severity, issue.Message, issue.StepId, name));
        }

        RaiseFlowValidationChanged();
    }

    private void RaiseFlowValidationChanged()
    {
        OnPropertyChanged(nameof(FlowValidationErrorCount));
        OnPropertyChanged(nameof(FlowValidationWarningCount));
        OnPropertyChanged(nameof(FlowValidationStateKind));
        OnPropertyChanged(nameof(FlowValidationStatusText));
    }

    internal void SetCurrentExecutingStepId(int? stepId)
    {
        if (_currentExecutingStepId == stepId)
        {
            return;
        }

        _currentExecutingStepId = stepId;
        UpdateExecutingFlowRow();
    }

    private void UpdateExecutingFlowRow()
    {
        foreach (var row in FlowRows)
        {
            row.IsExecuting = _currentExecutingStepId is { } stepId && row.Id == stepId;
        }
    }

    private void RefreshFlowAlgorithmOptions()
    {
        var entries = ProjectAlgorithm.List(Workspace.SelectedProject).ToList();
        Update(FlowSecurityAlgorithmOptions, false, FlowRows.Where(row => row.IsSecurityAlgorithmStep)
            .Select(row => row.SecurityAlgorithm));
        Update(FlowCrcAlgorithmOptions, true, FlowRows.Where(row => row.IsDownloadStep).Select(row => row.CrcAlgorithm));

        void Update(ObservableCollection<string> options, bool crc, IEnumerable<string> selected)
        {
            // 保留节点原始拼写和待修复名称。清空集合会让 WPF 双向绑定把已有选择写回为空。
            var names = selected.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct().ToList();
            var known = names.ToHashSet(ProjectAlgorithm.Names);
            names.AddRange(entries.Where(item => item.IsCrc == crc && item.Name.Length > 0 && known.Add(item.Name))
                .Select(item => item.Name));
            names.Sort(ProjectAlgorithm.Names);
            names.Insert(0, string.Empty);
            foreach (var removed in options.Except(names).ToArray())
            {
                options.Remove(removed);
            }
            for (var index = 0; index < names.Count; index++)
            {
                if (!options.Contains(names[index]))
                {
                    options.Insert(index, names[index]);
                }
            }
        }
    }

    private void InitializeFlowCommands()
    {
        LoadFlowCommand = FlowEditorCommand(
            ReloadFlowFromSelected,
            () => !string.IsNullOrWhiteSpace(Workspace.SelectedBootConfig)
                && !Workspace.IsProjectFlowDraft);
        SaveFlowCommand = FlowEditorCommand(
            SaveFlowConfig, () => CanEditNodes && !string.IsNullOrWhiteSpace(Workspace.SelectedBootConfig) && FlowRows.Count > 0);
        FlowRows.CollectionChanged += OnFlowRowsChanged;
        ValidateFlowCommand = FlowEditorCommand(() =>
        {
            var passed = ValidateFlowConfig();
            Log.AppendLog(passed
                ? $"流程校验通过，共 {FlowRows.Count} 个节点。"
                : "流程校验失败，请在流程配置页查看详细结果。");
        }, () => CanEditNodes);
        NewFlowCommand = FlowEditorCommand(OpenNewFlowProjectDialog);
        ConfirmNewFlowProjectCommand = FlowEditorCommand(
            ConfirmNewFlowProject,
            () => IsNewFlowProjectDialogVisible
                && !string.IsNullOrWhiteSpace(NewFlowProjectName)
                && (!CreateFlowProjectFromTemplate
                    || !string.IsNullOrWhiteSpace(SelectedFlowProjectTemplate)));
        CancelNewFlowProjectCommand = Workspace.CreateCommand(
            CloseNewFlowProjectDialog,
            () => IsNewFlowProjectDialogVisible);
    }
}

internal enum UnsavedChangesChoice
{
    Save,
    Discard,
    Cancel
}
