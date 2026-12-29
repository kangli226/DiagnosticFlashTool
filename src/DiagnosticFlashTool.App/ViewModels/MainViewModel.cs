using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Data;
using DiagnosticFlashTool.App.Utilities;
using DiagnosticFlashTool.App.Views;
using DiagnosticFlashTool.UI.Controls;
using DiagnosticFlashTool.Application;
using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class MainViewModel : ObservableObject, IAsyncDisposable
{
    private enum PageArea { Project, Tools, Shared }

    private sealed record PageDefinition(ShellPage Id, string Title, FluentIconKind Icon, PageArea Area,
        bool AdministratorOnly = false, Action<bool>? Enter = null, Action? Leave = null);

    private readonly PageDefinition[] _pages;
    private readonly FlashSessionViewModel _session;
    private Task? _disposeTask;
    private string _projectNavigationFilter = string.Empty;

    public MainViewModel() : this(UnsavedChangesDialog.Prompt)
    {
    }

    internal MainViewModel(Func<string, string, UnsavedChangesChoice> confirmLeave)
    {
        Workspace = new WorkspaceViewModel();
        var validator = new BootFlowValidator(Workspace);
        _session = new FlashSessionViewModel(Workspace, validator, new FlashSessionService());

        ProjectConfig = new ProjectConfigViewModel(Workspace, confirmLeave);
        FlowConfig = new FlowConfigViewModel(Workspace, validator, confirmLeave);
        AlgorithmConfig = new AlgorithmConfigViewModel(Workspace, FlowConfig, confirmLeave);
        Workspace.RegisterEditor(AlgorithmConfig);
        Workspace.RegisterEditor(ProjectConfig);
        Workspace.RegisterEditor(FlowConfig);

        _pages =
        [
            new(ShellPage.ProjectFirmwareFlash, "固件刷写", FluentIconKind.FlashOutline, PageArea.Project),
            new(ShellPage.DeveloperOptions, "开发者选项", FluentIconKind.Console, PageArea.Tools, AdministratorOnly: true),
            new(ShellPage.SystemLog, "操作日志", FluentIconKind.TextBoxOutline, PageArea.Tools),
            new(ShellPage.ProjectConfig, "项目配置", FluentIconKind.FolderCogOutline, PageArea.Tools,
                AdministratorOnly: true, Leave: ProjectConfig.CloseProjectEditor),
            new(ShellPage.FlowConfig, "流程配置", FluentIconKind.FileTreeOutline, PageArea.Tools,
                AdministratorOnly: true, Enter: FlowConfig.Activate, Leave: FlowConfig.CloseDialogs),
            new(ShellPage.AlgorithmConfig, "算法管理", FluentIconKind.FunctionVariant, PageArea.Tools,
                AdministratorOnly: true, Enter: _ => AlgorithmConfig.Activate(), Leave: AlgorithmConfig.Deactivate),
            new(ShellPage.SystemSettings, "系统设置", FluentIconKind.CogOutline, PageArea.Shared),
            new(ShellPage.ProjectFlashFlow, "刷写流程", FluentIconKind.FileTreeOutline, PageArea.Project,
                Enter: ActivateProjectFlashFlow)
        ];

        NavigateToSystemLogCommand = CreateNavigationCommand(ShellPage.SystemLog);
        Settings = new SystemSettingsViewModel(Workspace, _session.ProbeCanDeviceCoreAsync);
        NavigateToLogSettingsCommand = CreateSettingsCommand(SettingsSection.Log);
        OpenActiveProjectConfigCommand = CreateNavigationCommand(ShellPage.ProjectConfig, () => Workspace.HasSelectedProject);
        OpenProjectFlashFlowCommand = CreateNavigationCommand(ShellPage.ProjectFlashFlow);
        OpenProjectFirmwareFlashCommand = CreateNavigationCommand(ShellPage.ProjectFirmwareFlash);
        OpenActiveProjectFlowConfigCommand = CreateNavigationCommand(ShellPage.FlowConfig, () => Workspace.HasSelectedProject);
        NavigateToCanAdapterSettingsCommand = CreateSettingsCommand(SettingsSection.CanAdapter,
            () => !Workspace.IsConnected && Workspace.CanEditCanAdapter);

        DeveloperOptions = new DeveloperOptionsViewModel(Workspace, _session);
        OpenAlgorithmConfigCommand = CreateNavigationCommand(ShellPage.AlgorithmConfig, () => Workspace.HasSelectedProject);
        SystemLog.NavigateToLogSettingsCommand = NavigateToLogSettingsCommand;
        ProjectFirmwareFlash = new ProjectFirmwareFlashViewModel(_session, NavigateToCanAdapterSettingsCommand,
            OpenProjectFlashFlowCommand, NavigateToSystemLogCommand);
        ProjectFlashFlow = new ProjectFlashFlowViewModel(_session, OpenActiveProjectConfigCommand,
            OpenActiveProjectFlowConfigCommand, OpenProjectFirmwareFlashCommand);

        ProjectNavigationView = new ListCollectionView(ProjectNavigationItems);
        foreach (var page in _pages.Where(page => page.Area != PageArea.Project))
        {
            UdsNavigationItems.Add(CreateNavigationItem(page));
        }
        ToolNavigationGroups.Add(CreateToolNavigationGroup("工程与刷写",
            ShellPage.ProjectConfig, ShellPage.FlowConfig, ShellPage.AlgorithmConfig));
        ToolNavigationGroups.Add(CreateToolNavigationGroup("监控与日志", ShellPage.SystemLog));
        ToolNavigationGroups.Add(CreateToolNavigationGroup("系统与调试",
            ShellPage.DeveloperOptions, ShellPage.SystemSettings));
        SyncNavigationSelection();

        Workspace.Projects.CollectionChanged += OnProjectsChanged;
        Workspace.NavigationChanged += OnNavigationChanged;
        Workspace.PropertyChanged += OnWorkspaceChanged;
        Workspace.CommandsChanged += RefreshNavigationCommands;
        _session.ExecutingStepChanged += FlowConfig.SetCurrentExecutingStepId;
        _session.PropertyChanged += OnSessionChanged;
    }

    public WorkspaceViewModel Workspace { get; }
    public FlowConfigViewModel FlowConfig { get; }
    public ProjectConfigViewModel ProjectConfig { get; }
    public DeveloperOptionsViewModel DeveloperOptions { get; }
    public ProjectFirmwareFlashViewModel ProjectFirmwareFlash { get; }
    public ProjectFlashFlowViewModel ProjectFlashFlow { get; }
    public AlgorithmConfigViewModel AlgorithmConfig { get; }
    public SystemSettingsViewModel Settings { get; }
    public SystemLogViewModel SystemLog => Workspace.Log;

    public string WindowTitle => WorkspaceViewModel.IsFlashProjectsBuild ? "刷写项目工具" : "BOOT刷写工具";

    public string StatusBarDeviceText => Workspace.IsConnected
        ? $"设备：{_session.ConnectedDeviceText} / {_session.ActiveProtocolText} / {Workspace.SelectedBaudRate} / 通道 {Workspace.SelectedCanChannel}"
        : "设备：未连接";

    public string StatusBarProjectText => !Workspace.IsProjectWorkspace
        ? $"{Workspace.WorkspaceDescription} / BOOT：{FilePathDisplayFormatter.GetFileName(Workspace.SelectedBootConfig)}"
        : Workspace.SelectedProject is null ? "项目：未选择"
        : string.IsNullOrWhiteSpace(Workspace.SelectedBootConfig) ? $"项目：{Workspace.SelectedProject.ProjectName}"
        : $"项目：{Workspace.SelectedProject.ProjectName} / BOOT：{FilePathDisplayFormatter.GetFileName(Workspace.SelectedBootConfig)}";

    public string StatusBarStateText => Workspace.IsClosing ? "状态：正在退出"
        : $"状态：{(Workspace.IsLoadingConfiguration ? "正在加载配置" : _session.DownloadStatusText)}";

    public Task InitializeAsync(CancellationToken cancellationToken = default) => Workspace.InitializeAsync(cancellationToken);

    internal async Task<bool> TryCloseAsync()
    {
        if (_disposeTask is null && !Workspace.TryLeave("退出应用"))
        {
            return false;
        }

        await DisposeAsync();
        return true;
    }

    public ValueTask DisposeAsync() => new(_disposeTask ??= DisposeCoreAsync());

    private async Task DisposeCoreAsync()
    {
        try
        {
            await Task.WhenAll(Workspace.CloseAsync(), Settings.CloseAsync(), AlgorithmConfig.CloseAsync(),
                DeveloperOptions.SendManualFrameCommand.CancelAndWaitAsync(),
                DeveloperOptions.ExportFramesCommand.CancelAndWaitAsync(), SystemLog.ExportLogCommand.CancelAndWaitAsync(),
                _session.DisposeAsync().AsTask());
        }
        finally
        {
            Workspace.Projects.CollectionChanged -= OnProjectsChanged;
            Workspace.NavigationChanged -= OnNavigationChanged;
            Workspace.PropertyChanged -= OnWorkspaceChanged;
            Workspace.CommandsChanged -= RefreshNavigationCommands;
            _session.ExecutingStepChanged -= FlowConfig.SetCurrentExecutingStepId;
            _session.PropertyChanged -= OnSessionChanged;
        }
    }

    public ShellPage SelectedShellPage
    {
        get => Workspace.Navigation.Page;
        set
        {
            if (value == SelectedShellPage)
            {
                return;
            }

            if (_pages.FirstOrDefault(page => page.Id == value) is { } page)
            {
                NavigateTo(page, Workspace.SelectedProject);
            }
            else
            {
                RestoreNavigationSelection();
            }
        }
    }

    // 数字入口沿用已有顺序。WPF 内容区用 ShellPage 绑定，位置变化不影响导航规则。
    public int SelectedShellIndex
    {
        get => GetPageIndex(SelectedShellPage);
        set
        {
            if (GetPage(value) is { } page)
            {
                SelectedShellPage = page.Id;
            }
            else
            {
                RestoreNavigationSelection();
            }
        }
    }

    public ObservableCollection<ProjectNavigationGroupViewModel> ProjectNavigationItems { get; } = [];
    public ICollectionView ProjectNavigationView { get; }
    public ObservableCollection<ShellNavigationItemViewModel> UdsNavigationItems { get; } = [];
    public ObservableCollection<ShellNavigationGroupViewModel> ToolNavigationGroups { get; } = [];
    public int VisibleToolCount => UdsNavigationItems.Count(page => page.IsVisible);
    public RelayCommand OpenActiveProjectConfigCommand { get; }
    public RelayCommand OpenProjectFlashFlowCommand { get; }
    public RelayCommand OpenProjectFirmwareFlashCommand { get; }
    public RelayCommand OpenActiveProjectFlowConfigCommand { get; }
    public RelayCommand OpenAlgorithmConfigCommand { get; }
    public RelayCommand NavigateToCanAdapterSettingsCommand { get; }
    public RelayCommand NavigateToSystemLogCommand { get; }
    public RelayCommand NavigateToLogSettingsCommand { get; }

    public string ProjectNavigationFilter
    {
        get => _projectNavigationFilter;
        set
        {
            if (SetProperty(ref _projectNavigationFilter, value))
            {
                var filter = value.Trim();
                ProjectNavigationView.Filter = filter.Length == 0
                    ? null
                    : item => item is ProjectNavigationGroupViewModel group
                        && group.Project.ProjectName?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true;
            }
        }
    }

    public bool CanAccessPage(int pageIndex, bool projectWorkspace) =>
        GetPage(pageIndex) is { } page && (page.Area == PageArea.Project) == projectWorkspace && IsAvailableToRole(page);

    public bool NavigateToProjectPage(ProjectConfigEntry? project, int pageIndex) =>
        GetPage(pageIndex) is { Area: PageArea.Project } page && NavigateTo(page, project);

    public bool NavigateToUdsPage(int pageIndex) =>
        GetPage(pageIndex) is { Area: not PageArea.Project } page && NavigateTo(page);

    private PageDefinition? GetPage(int index) => (uint)index < (uint)_pages.Length ? _pages[index] : null;

    private int GetPageIndex(ShellPage page) => Array.FindIndex(_pages, definition => definition.Id == page);

    private bool IsAvailableToRole(PageDefinition page) => !page.AdministratorOnly || Workspace.IsSystemAdministrator;

    private bool CanNavigate(PageDefinition page, ProjectConfigEntry? project)
    {
        if (Workspace.IsClosing || !IsAvailableToRole(page))
        {
            return false;
        }

        return page.Area switch
        {
            PageArea.Shared => true,
            PageArea.Tools => Workspace.CanChangeWorkspace,
            _ => project is not null && Workspace.Projects.Contains(project)
                && (Workspace.CanChangeWorkspace || Workspace.IsProjectWorkspace && Workspace.IsFlashRunning
                    && ReferenceEquals(project, Workspace.SelectedProject))
        };
    }

    private bool NavigateTo(PageDefinition page, ProjectConfigEntry? project = null)
    {
        if (!CanNavigate(page, project))
        {
            RestoreNavigationSelection();
            return false;
        }

        var previous = Workspace.Navigation;
        var projectPage = page.Area == PageArea.Project;
        var requestedDraft = projectPage && ReferenceEquals(project, Workspace.DraftProject);
        var targetProjectWorkspace = projectPage || page.Area == PageArea.Shared && previous.IsProjectWorkspace;
        var modeChanged = previous.IsProjectWorkspace != targetProjectWorkspace;
        var projectChanged = projectPage && !ReferenceEquals(project, previous.Project);
        if (!modeChanged && !projectChanged && previous.Page == page.Id)
        {
            ExpandActiveProjectNavigation();
            SyncNavigationSelection();
            return true;
        }

        var action = modeChanged || projectChanged ? "切换刷写工作区" : "切换页面";
        // 在同一项目的流程和算法之间往返时，保留节点草稿。其他导航仍走统一离开确认。
        var keepFlow = (previous.Page, page.Id) is
            (ShellPage.FlowConfig, ShellPage.AlgorithmConfig) or (ShellPage.AlgorithmConfig, ShellPage.FlowConfig);
        if (Workspace.TryLeave(action, Commit, changesProject: projectChanged, keepEditor: keepFlow ? FlowConfig : null))
        {
            return true;
        }

        RestoreNavigationSelection();
        return false;

        bool Commit()
        {
            var current = Workspace.Navigation;
            // 保存项目表单可能替换集合中的对象，保留原来指向该项目的导航意图。
            if (projectPage && !requestedDraft && ReferenceEquals(project, previous.Project)
                && !ReferenceEquals(current.Project, previous.Project))
            {
                project = current.Project;
            }
            if (!CanNavigate(page, project))
            {
                return false;
            }

            Workspace.CommitNavigation(new(page.Id, targetProjectWorkspace, projectPage ? project : current.Project));
            return true;
        }
    }

    private RelayCommand CreateSettingsCommand(SettingsSection section, Func<bool>? canExecute = null)
    {
        var page = _pages.First(definition => definition.Id == ShellPage.SystemSettings);
        return Workspace.CreateCommand(() =>
        {
            if (NavigateTo(page))
            {
                Settings.SelectedSection = section;
            }
        }, () => (canExecute?.Invoke() ?? true) && CanNavigate(page, null));
    }

    private RelayCommand CreateNavigationCommand(ShellPage id, Func<bool>? canExecute = null)
    {
        var page = _pages.First(definition => definition.Id == id);
        return Workspace.CreateCommand(() => NavigateTo(page, Workspace.SelectedProject),
            () => (canExecute?.Invoke() ?? true) && CanNavigate(page, Workspace.SelectedProject));
    }

    private ShellNavigationItemViewModel CreateNavigationItem(PageDefinition page, ProjectConfigEntry? project = null) =>
        new(page.Title, page.Icon, page.Id, GetPageIndex(page.Id), project,
            Workspace.CreateCommand(() => NavigateTo(page, project), () => CanNavigate(page, project)));

    private ShellNavigationGroupViewModel CreateToolNavigationGroup(string title, params ShellPage[] pages) =>
        new(title, pages.Select(page => UdsNavigationItems.Single(item => item.Page == page)).ToArray());

    private void OnProjectsChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        foreach (var removed in ProjectNavigationItems.Where(item => !Workspace.Projects.Contains(item.Project)).ToList())
        {
            ProjectNavigationItems.Remove(removed);
        }
        for (var index = 0; index < Workspace.Projects.Count; index++)
        {
            var project = Workspace.Projects[index];
            var group = ProjectNavigationItems.FirstOrDefault(item => ReferenceEquals(item.Project, project));
            if (group is null)
            {
                group = new(project, _pages.Where(page => page.Area == PageArea.Project)
                    .Select(page => CreateNavigationItem(page, project)).ToArray());
                ProjectNavigationItems.Insert(index, group);
            }
            else if (ProjectNavigationItems.IndexOf(group) != index)
            {
                ProjectNavigationItems.Move(ProjectNavigationItems.IndexOf(group), index);
            }
        }
        SyncNavigationSelection();
    }

    private void OnNavigationChanged(ShellNavigationState previous)
    {
        if (previous.Page != SelectedShellPage)
        {
            _pages.First(page => page.Id == previous.Page).Leave?.Invoke();
            _pages.First(page => page.Id == SelectedShellPage).Enter?.Invoke(previous.IsProjectWorkspace != Workspace.IsProjectWorkspace);
            OnPropertyChanged(nameof(SelectedShellPage));
            OnPropertyChanged(nameof(SelectedShellIndex));
        }
        OnPropertyChanged(nameof(StatusBarProjectText));
        ExpandActiveProjectNavigation();
        SyncNavigationSelection();
    }

    private void ActivateProjectFlashFlow(bool _) => ProjectFlashFlow.Activate();

    private void OnWorkspaceChanged(object? sender, PropertyChangedEventArgs args)
    {
        switch (args.PropertyName)
        {
            case nameof(Workspace.IsSystemAdministrator):
                SyncNavigationSelection();
                break;
            case nameof(Workspace.SelectedBootConfig):
                OnPropertyChanged(nameof(StatusBarProjectText));
                break;
            case nameof(Workspace.IsConnected):
            case nameof(Workspace.SelectedDeviceType):
            case nameof(Workspace.SelectedBaudRate):
            case nameof(Workspace.SelectedCanChannel):
                OnPropertyChanged(nameof(StatusBarDeviceText));
                break;
            case nameof(Workspace.IsLoadingConfiguration):
            case nameof(Workspace.IsClosing):
                OnPropertyChanged(nameof(StatusBarStateText));
                break;
            case "":
                SyncNavigationSelection();
                OnPropertyChanged(nameof(StatusBarDeviceText));
                break;
        }
    }

    private void OnSessionChanged(object? sender, PropertyChangedEventArgs args)
    {
        switch (args.PropertyName)
        {
            case nameof(_session.DownloadStatusText):
                OnPropertyChanged(nameof(StatusBarStateText));
                break;
            case nameof(_session.ConnectedDeviceText):
            case nameof(_session.ActiveProtocolText):
                OnPropertyChanged(nameof(StatusBarDeviceText));
                break;
        }
    }

    private void ExpandActiveProjectNavigation()
    {
        if (Workspace.IsProjectWorkspace && ProjectNavigationItems.FirstOrDefault(
                group => ReferenceEquals(group.Project, Workspace.SelectedProject)) is { } activeGroup)
        {
            activeGroup.IsExpanded = true;
        }
    }

    private void RestoreNavigationSelection()
    {
        OnPropertyChanged(nameof(SelectedShellPage));
        OnPropertyChanged(nameof(SelectedShellIndex));
        SyncNavigationSelection();
    }

    private void SyncNavigationSelection()
    {
        foreach (var group in ProjectNavigationItems)
        {
            var selected = Workspace.IsProjectWorkspace && ReferenceEquals(group.Project, Workspace.SelectedProject);
            foreach (var page in group.Pages)
            {
                page.IsSelected = selected && page.Page == SelectedShellPage;
            }
        }
        foreach (var page in UdsNavigationItems)
        {
            page.IsVisible = IsAvailableToRole(_pages.First(definition => definition.Id == page.Page));
            page.IsSelected = page.Page == SelectedShellPage;
        }
        foreach (var group in ToolNavigationGroups)
        {
            group.RefreshVisibility();
        }
        OnPropertyChanged(nameof(VisibleToolCount));
        RefreshNavigationCommands();
    }

    private void RefreshNavigationCommands()
    {
        NavigateToSystemLogCommand.RaiseCanExecuteChanged();
        NavigateToLogSettingsCommand.RaiseCanExecuteChanged();
        NavigateToCanAdapterSettingsCommand.RaiseCanExecuteChanged();
        OpenActiveProjectConfigCommand.RaiseCanExecuteChanged();
        OpenActiveProjectFlowConfigCommand.RaiseCanExecuteChanged();
        OpenAlgorithmConfigCommand.RaiseCanExecuteChanged();
        OpenProjectFlashFlowCommand.RaiseCanExecuteChanged();
        OpenProjectFirmwareFlashCommand.RaiseCanExecuteChanged();

        foreach (var page in ProjectNavigationItems.SelectMany(group => group.Pages).Concat(UdsNavigationItems))
        {
            page.NavigateCommand.RaiseCanExecuteChanged();
        }
    }
}
