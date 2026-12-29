using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class AlgorithmConfigViewModel : ObservableObject, IWorkspaceEditor
{
    private const string All = "全部";
    private readonly FlowConfigViewModel _flow;
    private readonly Func<string, string, UnsavedChangesChoice> _confirmLeave;
    private AlgorithmItemViewModel[] _catalog = [];
    private bool _active;
    private bool _checking;
    private readonly AsyncRelayCommand _automaticCheck;
    private bool _referencesKnown;

    internal AlgorithmConfigViewModel(WorkspaceViewModel workspace, FlowConfigViewModel flow,
        Func<string, string, UnsavedChangesChoice> confirmLeave)
    {
        Workspace = workspace;
        _flow = flow;
        _confirmLeave = confirmLeave;
        AddCommand = workspace.CreateCommand(() => OpenEditor(new(null, null, SelectedGroup == AlgorithmConfigRow.Crc)),
            () => CanModify && ListAvailable);
        CopyCommand = workspace.CreateCommand(OpenCopy, () => CanModify && ListAvailable && CopyProjects.Count > 0);
        ConfirmCopyCommand = workspace.CreateCommand(CopySelected, () => CanModify && IsCopying && CopySource is not null);
        ConfirmDeleteCommand = workspace.CreateCommand(ConfirmDelete, () => CanModify && Deleting?.CanDelete == true);
        DismissCommand = workspace.CreateCommand(CloseDialog, () => DialogOpen);
        CloseEditorCommand = workspace.CreateCommand(CancelEdit, () => ShowEditor && !DialogOpen);
        SaveCommand = workspace.CreateCommand(() => Save(), () => CanModify && Editor?.Editable == true);
        BrowseCommand = workspace.CreateCommand(Browse, () => CanModify && Editor?.ShowDll == true);
        CheckCommand = workspace.CreateCommand(CheckEditor, () => Ready && Editor?.CanCheck == true);
        _automaticCheck = workspace.CreateAsyncCommand(CheckCatalogAsync, () => !_checking);
        RecheckCommand = workspace.CreateAsyncCommand(async token =>
        {
            var project = workspace.SelectedProject;
            BuildCatalog();
            await CheckCatalogAsync(token);
            if (_active && ReferenceEquals(project, workspace.SelectedProject))
            {
                // 文件可能在页外修复，也要更新流程校验和刷写预检。
                workspace.NotifyProjectAlgorithmsChanged();
            }
        }, () => ListAvailable && workspace.HasSelectedProject);
        ClearCommand = workspace.CreateCommand(ClearFilters, () => Ready);
        ToggleScriptsCommand = workspace.CreateCommand(() => ShowScripts = !ShowScripts, () => ListAvailable);
        Scripts = new(workspace, ToggleScriptsCommand);
        workspace.CommandsChanged += RefreshCommands;
        workspace.ProjectSelectionCommitted += () =>
        {
            if (_active)
            {
                Reset();
            }
        };
        workspace.SelectedFlowLoaded += _ =>
        {
            if (_active)
            {
                Reload();
            }
        };
    }

    public WorkspaceViewModel Workspace { get; }
    public ScriptCatalogViewModel Scripts { get; }
    public ObservableCollection<AlgorithmFilter> Filters { get; } =
        [new(All), new(AlgorithmConfigRow.Security), new(AlgorithmConfigRow.Crc)];
    public ObservableCollection<AlgorithmItemViewModel> Rows { get; } = [];
    public string[] Sources { get; } = ["全部来源", "内置", "外部 DLL", "自定义"];
    public RelayCommand AddCommand { get; }
    public RelayCommand CopyCommand { get; }
    public RelayCommand ConfirmCopyCommand { get; }
    public RelayCommand ConfirmDeleteCommand { get; }
    public RelayCommand DismissCommand { get; }
    public RelayCommand CloseEditorCommand { get; }
    public RelayCommand SaveCommand { get; }
    public RelayCommand BrowseCommand { get; }
    public RelayCommand CheckCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand ToggleScriptsCommand { get; }
    public AsyncRelayCommand RecheckCommand { get; }
    public bool Ready => _active && Workspace.CanManageProjects && !_checking;
    private bool ListAvailable => Ready && !ShowEditor && !DialogOpen;
    private bool CanModify => Ready && Workspace.HasSelectedProject && !ShowScripts;
    public string BootLabel => Workspace.IsProjectFlowDraft ? "项目草稿，保存流程后写入文件" : Workspace.FlowConfigFileDisplay;
    public bool ShowEditor => Editor is not null;
    public bool IsDeleting => Deleting is not null;
    public bool DialogOpen => IsCopying || IsDeleting;
    public bool PageEnabled => !DialogOpen;
    public bool ShowManager => !ShowScripts;
    public bool ShowScripts
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(ShowManager));
            }
        }
    }

    public bool IsCopying { get; private set => SetProperty(ref field, value); }
    public AlgorithmItemViewModel? Deleting { get; private set => SetProperty(ref field, value); }
    public AlgorithmEditorViewModel? Editor { get; private set => SetProperty(ref field, value); }
    public string Feedback { get; private set => SetProperty(ref field, value); } = "";
    public DiagnosticStatusKind FeedbackKind { get; private set => SetProperty(ref field, value); }
    public string Summary { get; private set => SetProperty(ref field, value); } = "";
    public DiagnosticStatusKind SummaryKind { get; private set => SetProperty(ref field, value); }
    public string EmptyText => Workspace.HasSelectedProject ? "没有匹配的算法" : "请先选择或新增项目";
    public bool IsEmpty => Rows.Count == 0;
    public string ListHint => !_referencesKnown && Workspace.HasSelectedProject
        ? "无法确认 BOOT 引用，已禁用改名和删除。"
        : "内置算法只读。删除项目算法前需解除引用。";

    public string SelectedGroup
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                ApplyFilters();
            }
        }
    } = All;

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
    } = "";

    public int SourceIndex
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

    internal void Activate()
    {
        _active = true;
        Reload();
    }

    internal void Deactivate()
    {
        _active = false;
        Reset();
    }

    private void Reset()
    {
        ShowScripts = false;
        CloseDialog();
        CloseEditor();
        _catalog = [];
        ApplyFilters();
    }

    private void Reload()
    {
        BuildCatalog();
        if (_catalog.Any(row => row.Entry.Dll is not null))
        {
            _automaticCheck.Execute(null);
        }
    }

    private void BuildCatalog()
    {
        var config = ReadBoot();
        _referencesKnown = config is not null;
        _catalog = Workspace.SelectedProject is { } project
            ? ProjectAlgorithm.List(project).Select(entry => new AlgorithmItemViewModel(this, entry, References(entry, config))).ToArray()
            : [];
        foreach (var item in _catalog.Where(row => row.Entry.Dll is null))
        {
            var result = Inspect(item.Entry, _catalog, Workspace.ProjectConfigPath);
            item.SetResult(result.Error);
        }
        OnPropertyChanged(nameof(BootLabel));
        ApplyFilters();
        RefreshCommands();
    }

    private BootConfig? ReadBoot()
    {
        // 尚未落盘的新项目只保护正在编辑的流程，原模板属于其他项目。
        if (Workspace.IsProjectFlowDraft)
        {
            return new BootConfig();
        }
        if (Workspace.SelectedBootConfig is not { } path)
        {
            return null;
        }
        try
        {
            return Workspace.BootRepository.Load(path);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            return null;
        }
    }

    private string[]? References(ProjectAlgorithm entry, BootConfig? config)
    {
        if (config is null)
        {
            return null;
        }

        // 已保存节点和编辑草稿都要保护。相同节点只展示一次。
        var saved = config.Flow.Where(step => entry.Matches(step.SecurityAlgorithm, step.CrcAlgorithm))
            .Select(step => $"{step.Id} · {step.Name}").ToList();
        var draft = _flow.FlowRows.Where(row => entry.Matches(row.SecurityAlgorithm, row.CrcAlgorithm))
            .Select(row => $"{row.Id} · {row.Name}").Except(saved).Select(name => $"{name}（草稿）");
        return saved.Concat(draft).ToArray();
    }

    private static (string? Error, string Platform) Inspect(ProjectAlgorithm entry, AlgorithmItemViewModel[] catalog,
        string path)
    {
        if (entry.IsBuiltIn)
        {
            return (null, "");
        }

        try
        {
            if (catalog.Count(item => item.Entry.SameKey(entry)) > 1)
            {
                return ("同类算法名称重复。", "");
            }
            if (entry.IsCrc)
            {
                entry.CreateCrc();
                return (null, "");
            }

            entry.CreateDll(path, out var platform);
            return (null, platform);
        }
        catch (Exception ex) when (ProjectAlgorithm.IsConfigError(ex))
        {
            return (ProjectAlgorithm.Describe(ex), "");
        }
    }

    private async Task CheckCatalogAsync(CancellationToken token)
    {
        _checking = true;
        ApplyFilters();
        Feedback = "";
        RefreshCommands();
        try
        {
            // 切换项目期间仍可能有文件检查在执行，旧结果不得回写新项目。
            while (_active && Workspace.HasSelectedProject)
            {
                var catalog = _catalog;
                var path = Workspace.ProjectConfigPath;
                var results = await Task.Run(() => catalog.Select(item =>
                {
                    token.ThrowIfCancellationRequested();
                    return Inspect(item.Entry, catalog, path);
                }).ToArray(), token);
                token.ThrowIfCancellationRequested();
                if (catalog != _catalog)
                {
                    continue;
                }
                for (var i = 0; i < catalog.Length; i++)
                {
                    catalog[i].SetResult(results[i].Error, results[i].Platform);
                }
                break;
            }
        }
        finally
        {
            _checking = false;
            ApplyFilters();
            RefreshCommands();
        }
    }

    private void ClearFilters()
    {
        SelectedGroup = All;
        SourceIndex = 0;
        SearchText = "";
        OnlyErrors = false;
    }

    private void ApplyFilters()
    {
        var errors = _catalog.Count(item => item.Category == DiagnosticStatusKind.Error);
        Summary = _catalog.Length == 0 ? "" : _checking ? "检查中…" : errors > 0 ? $"{errors} 项异常" : "检查通过";
        SummaryKind = _checking ? DiagnosticStatusKind.Running :
            errors > 0 ? DiagnosticStatusKind.Error : DiagnosticStatusKind.Success;
        var keyword = SearchText.Trim();
        var matches = _catalog.Where(item =>
            (!OnlyErrors || item.Category == DiagnosticStatusKind.Error)
            && (SourceIndex <= 0 || item.Source == Sources[SourceIndex])
            && (item.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || item.Location.Contains(keyword, StringComparison.OrdinalIgnoreCase))).ToList();
        foreach (var filter in Filters)
        {
            filter.Count = filter.Name == All ? matches.Count : matches.Count(item => item.Group == filter.Name);
            filter.Kind = filter.Name == SelectedGroup ? null : DiagnosticStatusKind.Neutral;
        }

        Rows.Clear();
        foreach (var item in matches.Where(item => SelectedGroup == All || item.Group == SelectedGroup))
        {
            Rows.Add(item);
        }
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(ListHint));
    }

    internal bool CanSelect(AlgorithmItemViewModel row) => ListAvailable && _catalog.Contains(row);

    internal void Edit(AlgorithmItemViewModel row)
    {
        OpenEditor(new(row, null, false));
        if (row.Category == DiagnosticStatusKind.Error)
        {
            Error(row.Detail);
        }
    }

    private void OpenEditor(AlgorithmEditorViewModel editor)
    {
        Feedback = "";
        Editor = editor;
        editor.PropertyChanged += (_, _) =>
        {
            Feedback = "";
            BrowseCommand.RaiseCanExecuteChanged();
        };
        RefreshCommands();
    }

    private void CloseEditor()
    {
        Editor = null;
        Feedback = "";
        RefreshCommands();
    }

    private void CancelEdit()
    {
        if (PrepareToLeave("关闭算法编辑器", out _) && Editor is not null)
        {
            CloseEditor();
        }
    }

    bool IWorkspaceEditor.HasPendingChanges => Editor is { Editable: true, IsDirty: true };

    bool IWorkspaceEditor.TryPrepareToLeave(string action, out Action? discardChanges) =>
        PrepareToLeave(action, out discardChanges);

    private bool PrepareToLeave(string action, out Action? discard)
    {
        discard = null;
        if (Editor is not { Editable: true, IsDirty: true } editor)
        {
            return true;
        }
        var label = string.IsNullOrWhiteSpace(editor.Name) ? "新增算法" : $"算法 {editor.Name}";
        var choice = _confirmLeave(label, action);
        if (choice == UnsavedChangesChoice.Discard)
        {
            discard = CloseEditor;
            return true;
        }
        return choice == UnsavedChangesChoice.Save && Save();
    }

    private void Browse()
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择供应商 Seed&Key DLL", Filter = "动态链接库 (*.dll)|*.dll", CheckFileExists = true
        };
        if (dialog.ShowDialog() == true && Editor is { } editor)
        {
            var directory = Path.GetDirectoryName(Workspace.ProjectConfigPath)!;
            var relative = Path.GetRelativePath(directory, dialog.FileName);
            editor.DllPath = relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                ? dialog.FileName : relative;
            if (string.IsNullOrWhiteSpace(editor.Name))
            {
                editor.Name = Path.GetFileNameWithoutExtension(dialog.FileName);
            }
            CheckEditor();
        }
    }

    private ProjectAlgorithm ValidateEditor(out string platform)
    {
        var editor = Editor!;
        var entry = editor.Build();
        if (!entry.IsBuiltIn && _catalog.Any(item => item != editor.Original && item.Entry.SameKey(entry)))
        {
            throw new ArgumentException("同类算法已使用此名称，请更换名称。");
        }
        platform = "";
        if (entry.IsCrc)
        {
            entry.CreateCrc();
        }
        else if (!entry.IsBuiltIn)
        {
            entry.CreateDll(Workspace.ProjectConfigPath, out platform);
        }
        return entry;
    }

    private void CheckEditor()
    {
        try
        {
            var entry = ValidateEditor(out var platform);
            var result = entry.IsCrc ? Editor!.VerifyCrc(entry.CreateCrc())
                : $"已识别为 {platform}，参数有效。未执行 DLL。";
            FeedbackKind = DiagnosticStatusKind.Success;
            Feedback = result;
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            Error(ProjectAlgorithm.Describe(ex));
        }
    }

    private bool Save()
    {
        if (!CanModify || Editor is not { Editable: true } editor)
        {
            return false;
        }
        ProjectAlgorithm entry;
        try
        {
            entry = ValidateEditor(out _);
            if (entry.IsCrc && !string.IsNullOrWhiteSpace(editor.Expected))
            {
                editor.VerifyCrc(entry.CreateCrc());
            }
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            Error("保存失败，" + ProjectAlgorithm.Describe(ex));
            return false;
        }

        try
        {
            Persist(editor.Original, entry);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            Error("保存失败，" + DescribeProjectError(ex));
            return false;
        }
        CloseEditor();
        ClearFilters();
        Reload();
        return true;
    }

    internal void RequestDelete(AlgorithmItemViewModel item)
    {
        Feedback = "";
        Deleting = item;
        RefreshCommands();
    }

    private void ConfirmDelete()
    {
        try
        {
            Persist(Deleting, null);
            CloseDialog();
            Reload();
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            Error("删除失败，" + DescribeProjectError(ex));
        }
    }

    private static string DescribeProjectError(Exception error) => error switch
    {
        FileNotFoundException or DirectoryNotFoundException => "找不到项目配置文件，请检查项目路径后重新加载。",
        UnauthorizedAccessException => "无法更新项目配置，请检查文件和目录的读写权限。",
        _ => error.Message
    };

    private void Persist(AlgorithmItemViewModel? original, ProjectAlgorithm? replacement)
    {
        var project = Workspace.SelectedProject!;
        if (original is not null && (replacement is null || original.Entry.Name != replacement.Name))
        {
            // 对话框打开后 BOOT 可能被外部工具修改。提交时重新核对，无法确认时保留原配置。
            if (!original.CanDelete || References(original.Entry, ReadBoot()) is not { Length: 0 })
            {
                throw new InvalidDataException("流程仍在引用此算法或 BOOT 无法读取，请核对后重试。");
            }
        }
        var items = _catalog.Where(item => item.Editable).ToList();
        var entries = items.Select(item => item.Entry).ToList();
        if (original is null)
        {
            entries.Add(replacement!);
        }
        else
        {
            var index = items.IndexOf(original);
            if (index < 0)
            {
                throw new InvalidDataException("算法清单已更新，请重新选择。");
            }
            if (replacement is null)
            {
                entries.RemoveAt(index);
            }
            else
            {
                entries[index] = replacement;
            }
        }

        var dlls = entries.Select(item => item.Dll).OfType<ProjectSeedKeyDllConfig>().ToList();
        var crcs = entries.Select(item => item.Crc).OfType<ProjectCrcConfig>().ToList();
        if (Workspace.IsProjectFlowDraft)
        {
            // 草稿随新流程整体保存或放弃，不能提前把未完成的项目写入项目清单。
            project.SeedKeyDll = dlls.FirstOrDefault();
            project.AdditionalSeedKeyDlls = dlls.Count > 1 ? dlls[1..] : null;
            project.CrcAlgorithms = crcs.Count > 0 ? crcs : null;
        }
        else
        {
            Workspace.ProjectRepository.SaveAlgorithms(project, dlls, crcs);
        }
        var action = replacement is null ? "删除" : original is null ? "新增" : "更新";
        var message = $"已{action}算法「{replacement?.Name ?? original!.Name}」";
        if (Workspace.IsProjectFlowDraft)
        {
            message += "（草稿，保存流程后生效）";
        }
        Workspace.NotifyProjectAlgorithmsChanged();
        Workspace.SetStatus(message, DiagnosticStatusKind.Success);
        Workspace.Log.AppendLog(message, project.ProjectName, message);
    }

    public IReadOnlyList<ProjectConfigEntry> CopyProjects => Workspace.Projects.Where(project =>
        project != Workspace.SelectedProject && project != Workspace.DraftProject &&
        (project.GetSeedKeyDlls().Any() || project.CrcAlgorithms?.Count > 0)).ToList();

    public ProjectConfigEntry? CopyProject
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                CopySources = value is null ? [] : ProjectAlgorithm.List(value).Where(entry => !entry.IsBuiltIn)
                    .Select(entry => new AlgorithmCopySource(entry)).ToList();
                OnPropertyChanged(nameof(CopySources));
                CopySource = CopySources.FirstOrDefault();
            }
        }
    }

    public IReadOnlyList<AlgorithmCopySource> CopySources { get; private set; } = [];
    public AlgorithmCopySource? CopySource
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                ConfirmCopyCommand.RaiseCanExecuteChanged();
            }
        }
    }

    private void OpenCopy()
    {
        Feedback = "";
        OnPropertyChanged(nameof(CopyProjects));
        CopyProject = CopyProjects.FirstOrDefault();
        IsCopying = true;
        RefreshCommands();
    }

    private void CopySelected()
    {
        var entry = CopySource!.Entry;
        CloseDialog();
        var editor = new AlgorithmEditorViewModel(null, entry, false);
        if (_catalog.Any(item => item.Entry.SameKey(entry)))
        {
            var suffix = 2;
            do
            {
                editor.Name = $"{entry.Name}_{suffix++}";
            }
            while (_catalog.Any(item => item.Entry.SameKey(entry with { Name = editor.Name })));
        }
        OpenEditor(editor);
    }

    private void CloseDialog()
    {
        Deleting = null;
        IsCopying = false;
        CopyProject = null;
        Feedback = "";
        RefreshCommands();
    }

    private static bool IsFileError(Exception ex) =>
        ProjectAlgorithm.IsConfigError(ex) || ex is JsonException or InvalidDataException or InvalidOperationException;

    private void Error(string message)
    {
        FeedbackKind = DiagnosticStatusKind.Error;
        Feedback = message;
    }

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(ShowEditor));
        OnPropertyChanged(nameof(IsDeleting));
        OnPropertyChanged(nameof(DialogOpen));
        OnPropertyChanged(nameof(PageEnabled));
        OnPropertyChanged(nameof(Ready));
        ClearCommand.RaiseCanExecuteChanged();
        AddCommand.RaiseCanExecuteChanged();
        CopyCommand.RaiseCanExecuteChanged();
        ConfirmCopyCommand.RaiseCanExecuteChanged();
        ConfirmDeleteCommand.RaiseCanExecuteChanged();
        CloseEditorCommand.RaiseCanExecuteChanged();
        DismissCommand.RaiseCanExecuteChanged();
        CheckCommand.RaiseCanExecuteChanged();
        SaveCommand.RaiseCanExecuteChanged();
        BrowseCommand.RaiseCanExecuteChanged();
        ToggleScriptsCommand.RaiseCanExecuteChanged();
        RecheckCommand.RaiseCanExecuteChanged();
        foreach (var item in _catalog)
        {
            item.EditCommand.RaiseCanExecuteChanged();
            item.DeleteCommand.RaiseCanExecuteChanged();
        }
    }

    internal Task CloseAsync() => Task.WhenAll(_automaticCheck.CancelAndWaitAsync(),
        RecheckCommand.CancelAndWaitAsync(), Scripts.CloseAsync());
}

public sealed class AlgorithmCopySource
{
    internal AlgorithmCopySource(ProjectAlgorithm entry) => Entry = entry;
    internal ProjectAlgorithm Entry { get; }
    public string Label => $"{Entry.Group} · {Entry.Name}";
}
