using System.Collections.ObjectModel;
using System.IO;
using DiagnosticFlashTool.App.Utilities;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Firmware;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Infrastructure.Can;
using DiagnosticFlashTool.Infrastructure.Configuration;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class WorkspaceViewModel : ObservableObject
{
#if FLASH_PROJECTS
    internal static bool IsFlashProjectsBuild => true;
#else
    internal static bool IsFlashProjectsBuild => false;
#endif

    internal WorkspaceViewModel(ConfigurationSnapshotLoader configurationLoader)
    {
        _configurationLoader = configurationLoader;
        Paths = CreateDefaultPaths();
        if (IsFlashProjectsBuild)
        {
            // 交付配置跟随程序版本，用户设置只记录本机操作选项。
            Paths.ProjectConfigPathOverride = Paths.BuiltInProjectConfigPath;
            Paths.BootConfigDirectoryOverride = Paths.BuiltInBootConfigDirectory;
            _adapter.SelectedBaudRateMode = CanAdapterSettings.ProjectBaudRateModeText;
        }
        _settingsRepository = new JsonAppSettingsRepository(Paths);
        ProjectRepository = new JsonProjectConfigRepository(Paths);
        BootRepository = new JsonBootConfigRepository(Paths);
        Log = new SystemLogViewModel(this);
        RefreshProjectsCommand = CreateCommand(() => RefreshWithConfirmation("重新加载项目列表"), () => CanChangeWorkspace);
        Projects.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasProjects));
            OnPropertyChanged(nameof(HasNoProjects));
            if (!_replacingProjects)
            {
                ProjectListChanged?.Invoke();
            }
        };
    }

    public SystemLogViewModel Log { get; }
    public RelayCommand RefreshProjectsCommand { get; }

    private readonly List<IWorkspaceEditor> _editors = [];
    private bool _preparingToLeave;
    internal bool HasPendingChanges => _editors.Any(editor => editor.HasPendingChanges);
    internal ShellNavigationState Navigation { get; private set; } = new(ShellPage.ProjectFirmwareFlash, true, null);
    internal event Action<ShellNavigationState>? NavigationChanged;
    internal event Action? ProjectSelectionCommitted;
    internal event Action? FirmwarePathsChanged;
    internal event Action? ConfigurationReplacing;
    internal event Action? ConfigurationChanged;
    internal event Action? ProjectListChanged;
    internal event Action? ProjectAlgorithmsChanged;
    internal void NotifyProjectAlgorithmsChanged() => ProjectAlgorithmsChanged?.Invoke();
    internal event Action<BootConfigReadResult>? SelectedFlowLoaded;
    // 预览共享加载结果。草稿项目仍由 IsProjectFlowDraft 阻止启动刷写。
    internal event Action<BootConfig?, string>? SavedFlowChanged;
    internal event Action? CommandsChanged;

    internal void RegisterEditor(IWorkspaceEditor editor) => _editors.Add(editor);

    internal bool TryLeave(string action, Func<bool>? commit = null, bool changesProject = false,
        IWorkspaceEditor? keepEditor = null)
    {
        if (_preparingToLeave || _disposed)
        {
            return false;
        }

        _preparingToLeave = true;
        try
        {
            List<Action> discards = [];
            foreach (var editor in _editors)
            {
                if (ReferenceEquals(editor, keepEditor) || !editor.HasPendingChanges)
                {
                    continue;
                }
                if (!editor.TryPrepareToLeave(action, out var discard))
                {
                    return false;
                }
                if (discard is not null)
                {
                    discards.Add(discard);
                }
            }

            // 显式选择其他项目时先提交目标，再移除旧草稿，避免通知暂时选中一个回退项目。
            if (changesProject && commit?.Invoke() == false)
            {
                return false;
            }
            foreach (var discard in discards)
            {
                discard();
            }
            return changesProject || commit?.Invoke() != false;
        }
        finally
        {
            _preparingToLeave = false;
        }
    }

    internal void UpdateSavedFlow(BootConfig? config, string emptyNotice = "当前 BOOT 配置没有流程节点。") =>
        SavedFlowChanged?.Invoke(config, emptyNotice);

    internal void RaiseCommandStates()
    {
        RefreshProjectsCommand.RaiseCanExecuteChanged();
        CommandsChanged?.Invoke();
    }

    internal Task CloseAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            _initializationCancellation?.Cancel();
            OnPropertyChanged(nameof(IsClosing));
            RaiseAvailability();
        }
        return _initializationTask ?? Task.CompletedTask;
    }

    private bool _disposed;
    internal bool IsClosing => _disposed;
    private bool _isFlashRunning;
    internal bool IsFlashRunning
    {
        get => _isFlashRunning;
        set
        {
            if (SetProperty(ref _isFlashRunning, value))
            {
                RaiseAvailability();
            }
        }
    }
    internal static readonly string DefaultLogFilePath = Path.Combine("logs", "DiagnosticFlashTool.log");
    internal const int DefaultLogRetentionDays = 30;
    internal const int DefaultLogMaxFileSizeMb = 10;
    private const int MinimumLogRetentionDays = 1;
    private const int MaximumLogRetentionDays = 3650;
    private const int MinimumLogMaxFileSizeMb = 1;
    private const int MaximumLogMaxFileSizeMb = 1024;
    internal const uint MaxStandardCanId = 0x7FF;
    internal const uint MaxExtendedCanId = 0x1FFFFFFF;
    internal const string AutoBaudRateModeText = CanAdapterSettings.AutoBaudRateModeText;

    internal readonly AppConfigurationPaths Paths;
    private readonly ConfigurationSnapshotLoader _configurationLoader;
    private readonly JsonAppSettingsRepository _settingsRepository;
    internal readonly JsonProjectConfigRepository ProjectRepository;
    internal readonly JsonBootConfigRepository BootRepository;
    internal readonly FirmwareLoader FirmwareLoader = new();
    internal BootConfig? DraftBootConfig;
    internal ProjectConfigEntry? DraftProject;
    private string? _selectedBootConfig;
    private readonly CanAdapterSettings _adapter = new();
    private string _logFilePath = DefaultLogFilePath;
    private string? _logFileIssue;
    private bool _keepRunningInTray;
    private bool _logFileEnabled = true;
    private bool _logAutoScrollEnabled = true;
    private bool _isConnected;
    private bool _isBusy = true;
    private int _logRetentionDays = DefaultLogRetentionDays;
    private int _logMaxFileSizeMb = DefaultLogMaxFileSizeMb;
    private string _statusText = "Ready";
    private DiagnosticStatusKind _statusKind = DiagnosticStatusKind.Neutral;

    private static AppConfigurationPaths CreateDefaultPaths()
    {
        if (IsFlashProjectsBuild)
        {
            return new AppConfigurationPaths
            {
                DefaultApplicationDataDirectory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "DOTRUST",
                    "DiagnosticFlashTool.FlashProjects")
            };
        }

        return new AppConfigurationPaths();
    }

    private bool _replacingProjects;
    public ObservableCollection<ProjectConfigEntry> Projects { get; } = [];
    public ObservableCollection<string> BootConfigFiles { get; } = [];
    public ObservableCollection<string> DeviceTypes => _adapter.DeviceTypes;
    public ObservableCollection<string> BaudRates => _adapter.BaudRates;
    public ObservableCollection<string> BaudRateModes => _adapter.BaudRateModes;
    public ObservableCollection<string> CanProtocols { get; } = ["CAN", "CANFD"];
    public ObservableCollection<string> CanChannels => _adapter.CanChannels;
    public ObservableCollection<AlgorithmConfigRow> AlgorithmRows { get; } = [];

    public ProjectConfigEntry? SelectedProject
    {
        get => Navigation.Project;
        set
        {
            // 集合替换时各页的选择框会短暂回写空值，最终选择由提交操作统一发布。
            if (_replacingProjects || ReferenceEquals(SelectedProject, value))
            {
                return;
            }

            if (!CanChangeWorkspace || !TryLeave("切换配置", () =>
                {
                    if (!CanChangeWorkspace || value is not null && !Projects.Contains(value))
                    {
                        return false;
                    }
                    CommitProjectSelection(value);
                    return true;
                }, changesProject: true))
            {
                OnPropertyChanged(nameof(SelectedProject));
            }
        }
    }

    internal void CommitProjectSelection(ProjectConfigEntry? project) =>
        CommitNavigation(Navigation with { Project = project });

    internal void ReplaceProject(int index, ProjectConfigEntry project, bool keepSessionFirmware = false)
    {
        _replacingProjects = true;
        try
        {
            Projects[index] = project;
        }
        finally
        {
            _replacingProjects = false;
        }
        ProjectListChanged?.Invoke();
        CommitNavigation(Navigation with { Project = project }, keepSessionFirmware: keepSessionFirmware);
    }

    internal void CommitNavigation(ShellNavigationState navigation, BootConfigReadResult? bootConfig = null,
        bool reload = false, bool keepSessionFirmware = false)
    {
        var previous = Navigation;
        var projectChanged = !ReferenceEquals(previous.Project, navigation.Project) || reload;
        var modeChanged = previous.IsProjectWorkspace != navigation.IsProjectWorkspace;
        if (!projectChanged && !modeChanged && previous.Page == navigation.Page)
        {
            return;
        }

        // 页、模式与项目先作为同一个值写入。配置加载和所有绑定通知都读取新上下文。
        Navigation = navigation;
        if (projectChanged)
        {
            var project = navigation.Project;
            var bootFile = project?.BootConfigFile?.Trim();
            SelectedBootConfig = string.IsNullOrWhiteSpace(bootFile) ? null : bootFile;
            if (project is not null && GetBaudRateSelectionMode() == BaudRateSelectionMode.Project
                && (!IsFlashProjectsBuild || !IsConnected))
            {
                SelectedBaudRate = project.BaudRate;
            }
            // 仅保存通信和安全参数时，保留操作员为本次刷写临时选择的固件。
            if (!keepSessionFirmware)
            {
                FirmwarePathsChanged?.Invoke();
            }
            ProjectSelectionCommitted?.Invoke();
            ReloadSelectedFlow(bootConfig);
            OnPropertyChanged(nameof(SelectedProject));
            OnPropertyChanged(nameof(HasSelectedProject));
            OnPropertyChanged(nameof(FlashCommunicationSummaryText));
            OnPropertyChanged(nameof(IsCanFdRequested));
        }
        if (modeChanged)
        {
            OnPropertyChanged(nameof(IsProjectWorkspace));
            OnPropertyChanged(nameof(IsUdsWorkspace));
        }
        if (projectChanged || modeChanged)
        {
            OnPropertyChanged(nameof(WorkspaceDescription));
        }
        NavigationChanged?.Invoke(previous);
        RaiseCommandStates();
    }

    internal void ReloadSelectedFlow(BootConfigReadResult? cached = null)
    {
        BootConfigReadResult result;
        string? emptyNotice = null;
        try
        {
            if (SelectedProject is null)
            {
                result = default;
                emptyNotice = "请在侧栏选择刷写项目。";
            }
            else if (SelectedBootConfig is null)
            {
                result = default;
                emptyNotice = "此项目未关联 BOOT 配置，请联系管理员配置。";
            }
            else
            {
                result = IsProjectFlowDraft ? new(DraftBootConfig, null)
                    : cached ?? new(BootRepository.Load(SelectedBootConfig), null);
            }
        }
        catch (Exception ex) when (ConfigurationSnapshotLoader.IsConfigurationException(ex))
        {
            result = new(null, ex);
        }

        if (result.Error is { } error)
        {
            emptyNotice = error is FileNotFoundException
                ? "找不到此项目的 BOOT 配置文件，请联系管理员检查文件路径。"
                : "无法读取此项目的 BOOT 流程，请联系管理员检查配置文件。";
        }
        UpdateSavedFlow(result.Config, emptyNotice ?? "当前 BOOT 配置没有流程节点。");
        SelectedFlowLoaded?.Invoke(result);
    }

    public string? SelectedBootConfig
    {
        get => _selectedBootConfig;
        private set
        {
            if (SetProperty(ref _selectedBootConfig, value))
            {
                OnPropertyChanged(nameof(FlowConfigFilePath));
                OnPropertyChanged(nameof(FlowConfigFileStatusKind));
                OnPropertyChanged(nameof(FlowConfigFileDisplay));
            }
        }
    }

    public string SelectedDeviceType
    {
        get => _adapter.SelectedDeviceType;
        set
        {
            if (SetProperty(ref _adapter.SelectedDeviceType, value))
            {
                DetectedCanDeviceInfo = null;
                SelectedCanChannel = _adapter.ResetCanChannels(2);
                SaveAppSettings();
            }
        }
    }

    public string SelectedBaudRate
    {
        get => _adapter.SelectedBaudRate;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && SetProperty(ref _adapter.SelectedBaudRate, value))
            {
                OnPropertyChanged(nameof(SettingsBaudRates));
                SaveAppSettings();
            }
        }
    }

    public string SelectedBaudRateMode
    {
        get => _adapter.SelectedBaudRateMode;
        set
        {
            var normalized = BaudRateModes.Contains(value) ? value : AutoBaudRateModeText;
            if (SetProperty(ref _adapter.SelectedBaudRateMode, normalized))
            {
                OnPropertyChanged(nameof(IsFixedBaudRate));
                if (normalized == CanAdapterSettings.ProjectBaudRateModeText && ActiveFlashConfiguration is not null)
                {
                    SelectedBaudRate = ActiveFlashConfiguration.BaudRate;
                }

                SaveAppSettings();
            }
        }
    }

    public bool IsFixedBaudRate => _adapter.IsFixedBaudRate;
    public IEnumerable<string> SettingsBaudRates => _adapter.SettingsBaudRates;

    public bool IsCanFdRequested => CanProtocolExtensions.Parse(ActiveFlashConfiguration?.CanProtocol) == CanProtocol.CanFd;

    public string SelectedCanFdDataBaudRate
    {
        get => _adapter.SelectedCanFdDataBaudRate;
        set
        {
            if (SetProperty(ref _adapter.SelectedCanFdDataBaudRate, value))
            {
                SaveAppSettings();
            }
        }
    }

    public bool UseBitRateSwitch
    {
        get => _adapter.UseBitRateSwitch;
        set
        {
            if (SetProperty(ref _adapter.UseBitRateSwitch, value))
            {
                SaveAppSettings();
            }
        }
    }

    public CanDeviceInfo? DetectedCanDeviceInfo
    {
        get => _adapter.DetectedCanDeviceInfo;
        internal set
        {
            if (SetProperty(ref _adapter.DetectedCanDeviceInfo, value))
            {
                OnPropertyChanged(nameof(DetectedDeviceText));
                OnPropertyChanged(nameof(CanFdCapabilityText));
            }
        }
    }

    public string DetectedDeviceText => _adapter.DetectedDeviceText;
    public string CanFdCapabilityText => _adapter.CanFdCapabilityText;

    public string SelectedCanChannel
    {
        get => _adapter.SelectedCanChannel;
        set
        {
            if (SetProperty(ref _adapter.SelectedCanChannel, value))
            {
                SaveAppSettings();
            }
        }
    }

    public bool KeepRunningInTray
    {
        get => _keepRunningInTray;
        set
        {
            if (SetProperty(ref _keepRunningInTray, value))
            {
                OnPropertyChanged(nameof(KeepRunningInTrayStatusText));
                SaveAppSettings();
                Log.AppendLog($"Run in background {(value ? "enabled" : "disabled")}.");
            }
        }
    }

    public string KeepRunningInTrayStatusText => KeepRunningInTray
        ? "关闭窗口时驻留到系统托盘"
        : "关闭窗口时直接退出程序";

    public bool LogFileEnabled
    {
        get => _logFileEnabled;
        set
        {
            if (SetProperty(ref _logFileEnabled, value))
            {
                _logFileIssue = null;
                NotifyLogFileStatusChanged();
                RaiseCommandStates();
                SaveAppSettings();
            }
        }
    }

    public string LogFilePath
    {
        get => _logFilePath;
        set
        {
            if (SetProperty(ref _logFilePath, value))
            {
                _logFileIssue = null;
                OnPropertyChanged(nameof(LogFileStatusPathText));
                NotifyLogFileStatusChanged();
                OnPropertyChanged(nameof(LogFilePathFullPath));
                SaveAppSettings();
            }
        }
    }

    internal void ReportLogFileIssue(string path, string? issue)
    {
        RunOnUi(() =>
        {
            if (LogFileEnabled && path == LogFilePathFullPath && _logFileIssue != issue)
            {
                _logFileIssue = issue;
                NotifyLogFileStatusChanged();
            }
        });
    }

    private void NotifyLogFileStatusChanged()
    {
        OnPropertyChanged(nameof(LogFileStatusText));
        OnPropertyChanged(nameof(LogFileStatusKind));
        OnPropertyChanged(nameof(LogFilePathDisplay));
    }

    public string LogFileStatusText => !LogFileEnabled
        ? "文件日志：未开启"
        : _logFileIssue is not null ? $"文件日志：{_logFileIssue}"
        : LogFileStatusKind == DiagnosticStatusKind.Warning ? "文件日志：路径不存在" : "文件日志：已开启";

    public DiagnosticStatusKind LogFileStatusKind => !LogFileEnabled
        ? DiagnosticStatusKind.Neutral
        : _logFileIssue is null && IsLogFileLocationAvailable(ResolveRuntimePath(LogFilePath))
            ? DiagnosticStatusKind.Success
            : DiagnosticStatusKind.Warning;

    public string LogFileStatusPathText => FilePathDisplayFormatter.GetFileName(LogFilePathFullPath);

    public string LogFilePathFullPath => ResolveRuntimePath(LogFilePath);

    public string LogFilePathDisplay => _logFileIssue is null
        ? ApplyPathStatus(LogFileStatusPathText, LogFileStatusKind)
        : $"{_logFileIssue} · {LogFileStatusPathText}";

    public bool LogAutoScrollEnabled
    {
        get => _logAutoScrollEnabled;
        set
        {
            if (SetProperty(ref _logAutoScrollEnabled, value))
            {
                SaveAppSettings();
            }
        }
    }

    public int LogRetentionDays
    {
        get => _logRetentionDays;
        set
        {
            var normalized = NormalizeLogRetentionDays(value);
            if (SetProperty(ref _logRetentionDays, normalized))
            {
                SaveAppSettings();
            }
        }
    }

    public int LogMaxFileSizeMb
    {
        get => _logMaxFileSizeMb;
        set
        {
            var normalized = NormalizeLogMaxFileSizeMb(value);
            if (SetProperty(ref _logMaxFileSizeMb, normalized))
            {
                SaveAppSettings();
            }
        }
    }

    public bool IsConnected
    {
        get => _isConnected;
        set
        {
            if (SetProperty(ref _isConnected, value))
            {
                OnPropertyChanged(nameof(CanEditCanAdapter));
                RaiseCommandStates();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaiseAvailability();
            }
        }
    }

    private void RaiseAvailability()
    {
        OnPropertyChanged(nameof(CanChangeWorkspace));
        OnPropertyChanged(nameof(CanEditCanAdapter));
        OnPropertyChanged(nameof(CanManageProjects));
        RaiseCommandStates();
    }

    public string StatusText
    {
        get => _statusText;
        set
        {
            if (SetProperty(ref _statusText, value))
            {
                StatusKind = ClassifyStatusText(value);
            }
        }
    }

    public DiagnosticStatusKind StatusKind
    {
        get => _statusKind;
        private set => SetProperty(ref _statusKind, value);
    }

    public string ScriptRootText => Paths.ScriptDirectory;
    public string AlgorithmCatalogText => AlgorithmRows.Count == 0 ? "未发现算法配置" : $"已发现 {AlgorithmRows.Count} 个算法配置";

    public string ApplicationDataDirectory => Paths.ApplicationDataDirectory;
    public DiagnosticStatusKind ApplicationDataDirectoryStatusKind => Directory.Exists(ApplicationDataDirectory)
        ? DiagnosticStatusKind.Neutral
        : DiagnosticStatusKind.Warning;
    public string ApplicationDataDirectoryDisplay => ApplyPathStatus(
        ApplicationDataDirectory,
        ApplicationDataDirectoryStatusKind);
    public string FlowConfigDirectory => Paths.BootConfigDirectory;
    public string FlowConfigDirectoryDisplay => ApplyPathStatus(
        FlowConfigDirectory,
        FlowConfigDirectoryStatusKind);
    public string FlowConfigFilePath => GetFlowConfigFilePath(SelectedBootConfig);
    internal string GetFlowConfigFilePath(string? file) => string.IsNullOrWhiteSpace(file)
        ? string.Empty : Path.Combine(FlowConfigDirectory, file);
    public string ProjectConfigPath => Paths.ProjectConfigPath;
    public DiagnosticStatusKind FlowConfigDirectoryStatusKind => Directory.Exists(FlowConfigDirectory)
        ? DiagnosticStatusKind.Neutral
        : DiagnosticStatusKind.Warning;
    public DiagnosticStatusKind FlowConfigFileStatusKind => !string.IsNullOrWhiteSpace(FlowConfigFilePath)
        && File.Exists(FlowConfigFilePath)
            ? DiagnosticStatusKind.Neutral
            : DiagnosticStatusKind.Warning;
    public DiagnosticStatusKind ProjectConfigPathStatusKind => File.Exists(ProjectConfigPath)
        ? DiagnosticStatusKind.Neutral
        : DiagnosticStatusKind.Warning;
    public string FlowConfigFileDisplay => string.IsNullOrWhiteSpace(FlowConfigFilePath)
        ? "未选择流程配置文件"
        : ApplyPathStatus(FilePathDisplayFormatter.GetFileName(FlowConfigFilePath), FlowConfigFileStatusKind);
    public string ProjectConfigPathDisplay => ApplyPathStatus(
        FilePathDisplayFormatter.GetFileName(ProjectConfigPath),
        ProjectConfigPathStatusKind);

    internal void SetStatus(string text, DiagnosticStatusKind kind)
    {
        StatusText = text;
        StatusKind = kind;
    }

    /// <summary>
    /// 将命令异常写入所属工作区的状态和日志。
    /// </summary>
    internal void HandleCommandException(Exception exception)
    {
        var summary = $"{exception.GetType().Name}: {exception.Message}";
        RunOnUi(() =>
        {
            SetStatus("操作失败", DiagnosticStatusKind.Error);
            Log.AppendLog($"命令执行失败 - {summary}", SelectedProject?.ProjectName, kind: DiagnosticStatusKind.Error);
        });

        // The in-memory entry stays readable; the full stack goes to the file log only.
        Log.WriteLogLine($"--- 命令异常 ---{Environment.NewLine}{exception}");
    }

    internal static DiagnosticStatusKind ClassifyStatusText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return DiagnosticStatusKind.Neutral;
        }

        if (ContainsAny(text, "failed", "failure", "error", "timeout", "timed out", "nrc", "negative response", "失败", "错误", "超时", "不通过"))
        {
            return DiagnosticStatusKind.Error;
        }

        if (ContainsAny(text, "cancel", "canceled", "cancelled", "skip", "warning", "取消", "跳过", "告警", "警告"))
        {
            return DiagnosticStatusKind.Warning;
        }

        // disconnected 包含 connected，应在错误、警告之后，成功之前判断。
        if (ContainsAny(text, "ready", "idle", "disconnected", "未开始", "断开"))
        {
            return DiagnosticStatusKind.Neutral;
        }

        if (ContainsAny(text, "running", "flashing", "download", "executing", "pending", "step ", "执行中", "下载中", "运行", "检测中", "等待"))
        {
            return DiagnosticStatusKind.Running;
        }

        if (ContainsAny(text, "success", "succeeded", "completed", "saved", "connected", "ok", "pass", "完成", "已连接", "通过", "保存"))
        {
            return DiagnosticStatusKind.Success;
        }

        return DiagnosticStatusKind.Neutral;
    }

    internal static bool ContainsAny(string value, params string[] keywords)
    {
        foreach (var keyword in keywords)
        {
            if (value.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static void RunOnUi(Action action)
    {
        var dispatcher = WpfApplication.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
            return;
        }

        // Queued rather than blocking: the CAN receive loop and flash callbacks run on
        // background threads, and they must never wait for the UI thread. A blocking
        // Invoke deadlocks as soon as the UI thread is busy or shutting down.
        // Callers on the UI thread still take the synchronous fast path above.
        try
        {
            dispatcher.BeginInvoke(action);
        }
        catch (Exception ex) when (ex is TaskCanceledException or InvalidOperationException)
        {
            // The dispatcher is shutting down, so UI updates are no longer possible.
        }
    }

    private string RuntimeFileDirectory => IsFlashProjectsBuild ? Paths.ApplicationDataDirectory : Paths.RootDirectory;

    internal string ResolveRuntimePath(string path)
    {
        return Path.IsPathRooted(path)
            ? path
            : Path.Combine(RuntimeFileDirectory, path);
    }

    internal string ToRuntimeRelativePath(string path)
    {
        try
        {
            var root = Path.GetFullPath(RuntimeFileDirectory);
            var fullPath = Path.GetFullPath(path);
            var relativePath = Path.GetRelativePath(root, fullPath);

            if (!Path.IsPathRooted(relativePath)
                && relativePath != ".."
                && !relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                && !relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
            {
                return relativePath;
            }
        }
        catch
        {
            // Keep the absolute path if it cannot be safely relativized.
        }

        return path;
    }

    private static string ApplyPathStatus(string displayPath, DiagnosticStatusKind statusKind)
        => statusKind == DiagnosticStatusKind.Warning
            ? $"路径缺失 · {displayPath}"
            : displayPath;
    private const string StandardRoleText = "普通用户";
    private const string AdministratorRoleText = "系统管理员";
    private string _selectedUserRole = StandardRoleText;

    public IReadOnlyList<string> UserRoles { get; } = [StandardRoleText, AdministratorRoleText];
    public bool IsProjectWorkspace => Navigation.IsProjectWorkspace;
    public bool IsUdsWorkspace => !IsProjectWorkspace;
    public bool CanConfigureProjects => !IsFlashProjectsBuild;
    public string GeneralSettingsTitle => CanConfigureProjects ? "常规与权限" : "常规";
    public bool IsSystemAdministrator => CanConfigureProjects && SelectedUserRole == AdministratorRoleText;
    public bool CanChangeWorkspace => !IsBusy && !IsFlashRunning && !IsClosing;
    public bool CanEditCanAdapter => CanChangeWorkspace && (CanConfigureProjects || !IsConnected);
    public bool CanManageProjects => IsSystemAdministrator && CanChangeWorkspace;
    public bool HasProjects => Projects.Count > 0;
    public bool HasNoProjects => !HasProjects;
    public string NoProjectsText => _isLoadingConfiguration ? "正在加载项目…" : ConfigurationError ?? EmptyProjectsText;
    private static string EmptyProjectsText => IsFlashProjectsBuild ? "发布包中暂无刷写项目，请联系交付人员。"
        : "暂无项目，请联系管理员新增";
    public bool HasSelectedProject => SelectedProject is not null;
    internal ProjectConfigEntry? ActiveFlashConfiguration => SelectedProject;
    internal bool IsProjectFlowDraft => DraftProject is not null
        && ReferenceEquals(SelectedProject, DraftProject);

    public string WorkspaceDescription => IsProjectWorkspace
        ? SelectedProject is null ? "请选择或新增一个项目" : $"项目：{SelectedProject.ProjectName}"
        : SelectedProject is null ? "工具与设置（未选择项目）" : $"工具与设置 / 项目：{SelectedProject.ProjectName}";

    public string FlashCommunicationSummaryText => ActiveFlashConfiguration is not { } configuration
        ? "请先选择项目"
        : $"物理请求 {configuration.PhysicalRequestId} / 功能请求 {configuration.FunctionalRequestId} / 响应 {configuration.ResponseAddressId} / {configuration.CanProtocol} / {configuration.BaudRate}";

    public string SelectedUserRole
    {
        get => _selectedUserRole;
        set
        {
            if (!CanConfigureProjects || !UserRoles.Contains(value) || value == _selectedUserRole)
            {
                return;
            }
            if (!CanChangeWorkspace || !TryLeave("切换权限"))
            {
                OnPropertyChanged();
                return;
            }

            _selectedUserRole = value;
            if (!IsSystemAdministrator)
            {
                CommitNavigation(Navigation with { Page = ShellPage.SystemSettings, IsProjectWorkspace = true });
            }
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSystemAdministrator));
            OnPropertyChanged(nameof(CanManageProjects));
            ConfigurationReplacing?.Invoke();
            RaiseCommandStates();
            SaveAppSettings();
            Log.AppendLog($"当前权限已切换为{value}。");
        }
    }

    internal RelayCommand AdministratorCommand(Action execute, Func<bool>? canExecute = null) =>
        CreateCommand(execute, () => IsSystemAdministrator && CanChangeWorkspace && (canExecute?.Invoke() ?? true));

    internal RelayCommand CreateCommand(Action execute, Func<bool>? canExecute = null) =>
        new(execute, () => !IsClosing && (canExecute?.Invoke() ?? true), HandleCommandException);

    internal AsyncRelayCommand CreateAsyncCommand(Func<CancellationToken, Task> execute, Func<bool>? canExecute = null) =>
        new(execute, () => !IsClosing && (canExecute?.Invoke() ?? true), HandleCommandException);

    private Task? _initializationTask;
    private CancellationTokenSource? _initializationCancellation;
    private bool _isLoadingConfiguration = true;
    private string? _configurationError;
    internal string? ConfigurationError => _configurationError;

    public bool CanEditSettings => !_isLoadingConfiguration;
    internal bool IsLoadingConfiguration => _isLoadingConfiguration;

    internal enum ConfigurationPathKind
    {
        ApplicationDataDirectory,
        ProjectConfigFile,
        BootConfigDirectory
    }

    /// <summary>窗口加载后读取本机设置与项目配置。重复调用等待同一次初始化。</summary>
    /// <remarks>由拥有此视图模型的 UI 线程调用，以便在读取后更新绑定集合。</remarks>
    public Task InitializeAsync(CancellationToken cancellationToken = default) =>
        _initializationTask ??= InitializeConfigurationAsync(cancellationToken);

    private async Task InitializeConfigurationAsync(CancellationToken cancellationToken)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _initializationCancellation = cancellation;
        var token = cancellation.Token;
        var paths = CopyConfigurationPaths();
        try
        {
            var (settings, migrate) = await Task.Run(() => ReadAppSettings(paths), token);
            token.ThrowIfCancellationRequested();
            ApplyConfigurationPaths(paths);
            NotifyConfigurationPathsChanged();
            if (settings is not null)
            {
                ApplyAppSettings(settings);
            }

            if (migrate)
            {
                await SaveStartupSettingsAsync(paths, token);
            }

            var savedBaudRate = SelectedBaudRate;
            var (configuration, directoryError) = await Task.Run(() => LoadInitialConfiguration(paths, token), token);
            token.ThrowIfCancellationRequested();
            ApplyConfiguration(configuration, FindProjectAfterReload(configuration));
            if (directoryError is not null)
            {
                ReportConfigurationError("初始化应用数据目录失败，请检查目录权限。", directoryError);
            }

            if (savedBaudRate != SelectedBaudRate)
            {
                await SaveStartupSettingsAsync(paths, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            if (!_disposed)
            {
                SetConfigurationError("已取消加载配置，可重新加载项目列表。");
            }
        }
        catch (Exception ex) when (ConfigurationSnapshotLoader.IsConfigurationException(ex))
        {
            var message = IsFlashProjectsBuild
                ? "读取交付配置失败，请联系交付人员检查发布包。"
                : "读取配置失败，请在系统设置中检查配置路径。";
            UpdateSavedFlow(null, message);
            ReportConfigurationError(message, ex);
        }
        finally
        {
            _initializationCancellation = null;
            if (!_disposed)
            {
                SetConfigurationLoading(false);
            }
        }
    }

    private (ConfigurationSnapshot Configuration, Exception? DirectoryError) LoadInitialConfiguration(
        AppConfigurationPaths paths, CancellationToken cancellationToken)
    {
        Exception? directoryError = null;
        try
        {
            InitializeApplicationData(paths, cancellationToken);
        }
        catch (Exception ex) when (ConfigurationSnapshotLoader.IsConfigurationException(ex))
        {
            // 目录补齐失败时，仍可读取已有配置或独立版随包提供的项目。
            directoryError = ex;
        }

        return (_configurationLoader.LoadConfiguration(paths, FirmwareLoader, cancellationToken), directoryError);
    }

    private void RefreshWithConfirmation(string action)
    {
        if (!TryLeave(action))
        {
            return;
        }

        try
        {
            Refresh();
        }
        catch (Exception ex) when (ConfigurationSnapshotLoader.IsConfigurationException(ex))
        {
            ReportConfigurationError("重新加载配置失败，请检查配置文件。", ex);
        }
    }

    internal void Refresh()
    {
        var configuration = _configurationLoader.LoadConfiguration(Paths, FirmwareLoader, CancellationToken.None);
        ApplyConfiguration(configuration, FindProjectAfterReload(configuration));
    }

    internal async Task RefreshAsync(CancellationToken cancellationToken)
    {
        var configuration = await Task.Run(
            () => _configurationLoader.LoadConfiguration(Paths, FirmwareLoader, cancellationToken), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        ApplyConfiguration(configuration, FindProjectAfterReload(configuration));
    }

    private ProjectConfigEntry? FindProjectAfterReload(ConfigurationSnapshot configuration) =>
        configuration.Projects.FirstOrDefault(project =>
            string.Equals(project.ProjectName, SelectedProject?.ProjectName, StringComparison.OrdinalIgnoreCase))
        ?? configuration.Projects.FirstOrDefault();

    private void ApplyConfiguration(ConfigurationSnapshot configuration, ProjectConfigEntry? selectedProject)
    {
        DraftProject = null;
        DraftBootConfig = null;
        ConfigurationReplacing?.Invoke();
        SetConfigurationError(null);

        // 批量重载只在项目全部就绪后筛选一次。切换角色也会触发 ConfigurationReplacing。
        _replacingProjects = true;
        try
        {
            Projects.Clear();
            foreach (var project in configuration.Projects)
            {
                Projects.Add(project);
            }
        }
        finally
        {
            _replacingProjects = false;
            ProjectListChanged?.Invoke();
        }

        BootConfigFiles.Clear();
        foreach (var file in configuration.BootFiles)
        {
            BootConfigFiles.Add(file);
        }

        ApplyAlgorithms(configuration.Algorithms);

        var bootFile = selectedProject?.BootConfigFile?.Trim() ?? string.Empty;
        CommitNavigation(Navigation with { Project = selectedProject },
            configuration.ProjectBootConfigs.TryGetValue(bootFile, out var bootConfig) ? bootConfig : null, reload: true);
        if (selectedProject is null)
        {
            UpdateSavedFlow(null, EmptyProjectsText);
        }
        NotifyConfigurationPathsChanged();
        ConfigurationChanged?.Invoke();
        Log.AppendLog($"Configuration loaded: projects={Projects.Count}, boot={BootConfigFiles.Count}",
            SelectedProject?.ProjectName, $"已加载 {Projects.Count} 个项目、{BootConfigFiles.Count} 个 BOOT 配置");
    }

    private void NotifyConfigurationPathsChanged()
    {
        OnPropertyChanged(nameof(ApplicationDataDirectory));
        OnPropertyChanged(nameof(ApplicationDataDirectoryDisplay));
        OnPropertyChanged(nameof(ApplicationDataDirectoryStatusKind));
        OnPropertyChanged(nameof(ScriptRootText));
        OnPropertyChanged(nameof(FlowConfigDirectory));
        OnPropertyChanged(nameof(FlowConfigDirectoryDisplay));
        OnPropertyChanged(nameof(FlowConfigFilePath));
        OnPropertyChanged(nameof(FlowConfigFileDisplay));
        OnPropertyChanged(nameof(FlowConfigFileStatusKind));
        OnPropertyChanged(nameof(ProjectConfigPath));
        OnPropertyChanged(nameof(ProjectConfigPathDisplay));
        OnPropertyChanged(nameof(FlowConfigDirectoryStatusKind));
        OnPropertyChanged(nameof(ProjectConfigPathStatusKind));
        NotifyLogFileStatusChanged();
        OnPropertyChanged(nameof(LogFilePathFullPath));
    }

    internal async Task<bool> ChangeConfigurationPathAsync(ConfigurationPathKind kind, string path,
        CancellationToken cancellationToken = default)
    {
        if (_disposed || !CanManageProjects)
        {
            return false;
        }

        var updateDataLocation = kind == ConfigurationPathKind.ApplicationDataDirectory;
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var paths = CopyConfigurationPaths();
        string? previousPath;
        string label;
        switch (kind)
        {
            case ConfigurationPathKind.ApplicationDataDirectory:
                previousPath = paths.ApplicationDataDirectory;
                paths.ConfigDirectoryOverride = path;
                label = "应用数据目录";
                break;
            case ConfigurationPathKind.ProjectConfigFile:
                previousPath = paths.ProjectConfigPathOverride;
                paths.ProjectConfigPathOverride = path;
                label = "项目配置文件";
                break;
            case ConfigurationPathKind.BootConfigDirectory:
                previousPath = paths.BootConfigDirectoryOverride;
                paths.BootConfigDirectoryOverride = path;
                label = "流程配置目录";
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (previousPath is not null && string.Equals(Path.TrimEndingDirectorySeparator(previousPath),
                path, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        SetConfigurationLoading(true);
        try
        {
            var configuration = await Task.Run(LoadCandidate, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (HasPendingChanges)
            {
                if (!TryLeave($"切换{label}"))
                {
                    return false;
                }

                // 确认期间保存草稿可能更新候选位置也会读取的配置。
                configuration = await Task.Run(LoadCandidate, cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();

            var selectedProject = FindProjectAfterReload(configuration);
            var settings = CaptureAppSettings(paths);
            if (selectedProject is not null && GetBaudRateSelectionMode() == BaudRateSelectionMode.Project)
            {
                settings.SelectedBaudRate = selectedProject.BaudRate;
            }

            // 提交开始前可取消。保存完成后应用同一份快照，避免运行路径与下次启动的路径分离。
            await Task.Run(() =>
            {
                var repository = new JsonAppSettingsRepository(paths);
                if (updateDataLocation)
                {
                    repository.SaveAndSelectDataDirectory(settings);
                }
                else
                {
                    repository.Save(settings);
                }
            }, cancellationToken);
            if (!_disposed)
            {
                ApplyConfigurationPaths(paths);
                ApplyConfiguration(configuration, selectedProject);
                SettingsSaveKind = DiagnosticStatusKind.Success;
                SetStatus($"已更改{label}", DiagnosticStatusKind.Success);
            }
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (!_disposed)
            {
                SetStatus($"已取消更改{label}", DiagnosticStatusKind.Neutral);
            }
            return false;
        }
        catch (Exception ex) when (ConfigurationSnapshotLoader.IsConfigurationException(ex) || ex is AggregateException)
        {
            if (!_disposed)
            {
                ReportConfigurationError($"更改{label}失败，请检查所选位置或文件。", ex);
            }
            return false;
        }
        finally
        {
            if (!_disposed)
            {
                SetConfigurationLoading(false);
            }
        }

        ConfigurationSnapshot LoadCandidate()
        {
            if (updateDataLocation)
            {
                InitializeApplicationData(paths, cancellationToken);
            }
            return _configurationLoader.LoadConfiguration(paths, FirmwareLoader, cancellationToken,
                requireProjectFile: kind == ConfigurationPathKind.ProjectConfigFile,
                requireBootDirectory: kind == ConfigurationPathKind.BootConfigDirectory);
        }
    }

    private void SetConfigurationLoading(bool loading)
    {
        _isLoadingConfiguration = loading;
        IsBusy = loading;
        OnPropertyChanged(nameof(CanEditSettings));
        OnPropertyChanged(nameof(NoProjectsText));
        OnPropertyChanged(nameof(IsLoadingConfiguration));
    }

    private void SetConfigurationError(string? message)
    {
        if (SetProperty(ref _configurationError, message, nameof(ConfigurationError)))
        {
            OnPropertyChanged(nameof(NoProjectsText));
        }
    }

    private void ReportConfigurationError(string message, Exception exception)
    {
        SetConfigurationError(message);
        SetStatus(message, DiagnosticStatusKind.Error);
        Log.AppendLog($"{message} {exception.Message}", SelectedProject?.ProjectName, kind: DiagnosticStatusKind.Error);
    }

    private AppConfigurationPaths CopyConfigurationPaths() => new()
    {
        RootDirectory = Paths.RootDirectory,
        DefaultApplicationDataDirectory = Paths.DefaultApplicationDataDirectory,
        ConfigDirectoryOverride = Paths.ConfigDirectoryOverride,
        ProjectConfigPathOverride = Paths.ProjectConfigPathOverride,
        BootConfigDirectoryOverride = Paths.BootConfigDirectoryOverride
    };

    private void ApplyConfigurationPaths(AppConfigurationPaths paths)
    {
        Paths.ConfigDirectoryOverride = paths.ConfigDirectoryOverride;
        Paths.ProjectConfigPathOverride = paths.ProjectConfigPathOverride;
        Paths.BootConfigDirectoryOverride = paths.BootConfigDirectoryOverride;
    }

    private static void InitializeApplicationData(AppConfigurationPaths paths, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(paths.ApplicationDataDirectory);

        // 安装资源只补齐缺失文件。单独指定的配置由用户管理。
        if (paths.ProjectConfigPathOverride is null)
        {
            CopyFileIfMissing(paths.BuiltInProjectConfigPath, paths.ProjectConfigPath);
        }
        if (paths.BootConfigDirectoryOverride is null)
        {
            CopyDirectoryMissing(paths.BuiltInBootConfigDirectory, paths.BootConfigDirectory, cancellationToken);
        }
        CopyDirectoryMissing(paths.BuiltInScriptDirectory, paths.ScriptDirectory, cancellationToken);
    }

    private (AppSettingsSnapshot? Settings, bool Migrate) ReadAppSettings(AppConfigurationPaths paths)
    {
        try
        {
            if (CanConfigureProjects)
            {
                paths.ConfigDirectoryOverride = new JsonDataLocationRepository(paths).Load();
            }
            var (settings, migrate) = new JsonAppSettingsRepository(paths).Load(allowLegacy: CanConfigureProjects);
            if (settings is not null && CanConfigureProjects)
            {
                paths.ProjectConfigPathOverride = string.IsNullOrWhiteSpace(settings.ProjectConfigPath)
                    ? null : settings.ProjectConfigPath;
                paths.BootConfigDirectoryOverride = string.IsNullOrWhiteSpace(settings.FlowConfigDirectory)
                    ? null : settings.FlowConfigDirectory;
            }
            return (settings, migrate);
        }
        catch (Exception ex) when (ConfigurationSnapshotLoader.IsConfigurationException(ex))
        {
            // 本机设置不可读时沿用默认值，仍可加载项目。
            return default;
        }
    }

    private void ApplyAppSettings(AppSettingsSnapshot settings)
    {
        _keepRunningInTray = settings.KeepRunningInTray;
        if (CanConfigureProjects)
        {
            _selectedUserRole = settings.UserRole == AdministratorRoleText ? AdministratorRoleText : StandardRoleText;
            _adapter.ApplyBaudRateMode(settings);
        }
        _logFileIssue = null;
        _logFileEnabled = settings.LogFileEnabled;
        if (!string.IsNullOrWhiteSpace(settings.LogFilePath))
        {
            _logFilePath = settings.LogFilePath;
        }
        _logRetentionDays = NormalizeLogRetentionDays(settings.LogRetentionDays);
        _logMaxFileSizeMb = NormalizeLogMaxFileSizeMb(settings.LogMaxFileSizeMb);
        _logAutoScrollEnabled = settings.LogAutoScrollEnabled;
        _adapter.ApplyDeviceSettings(settings);

        // 设置在窗口绑定后加载，通知所有依赖属性而不触发单项设置的保存。
        OnPropertyChanged(string.Empty);
    }

    private AppSettingsSnapshot CaptureAppSettings(AppConfigurationPaths paths) => new()
    {
        KeepRunningInTray = KeepRunningInTray,
        UserRole = SelectedUserRole,
        AutoSearchBaudRate = SelectedBaudRateMode == AutoBaudRateModeText,
        BaudRateSelectionMode = GetBaudRateSelectionMode().ToConfigValue(),
        LogFileEnabled = LogFileEnabled,
        LogFilePath = LogFilePath,
        LogRetentionDays = LogRetentionDays,
        LogMaxFileSizeMb = LogMaxFileSizeMb,
        LogAutoScrollEnabled = LogAutoScrollEnabled,
        SelectedDeviceType = SelectedDeviceType,
        SelectedBaudRate = SelectedBaudRate,
        SelectedCanChannel = SelectedCanChannel,
        CanFdDataBaudRate = SelectedCanFdDataBaudRate,
        UseBitRateSwitch = UseBitRateSwitch,
        ProjectConfigPath = CanConfigureProjects ? paths.ProjectConfigPathOverride : null,
        FlowConfigDirectory = CanConfigureProjects ? paths.BootConfigDirectoryOverride : null
    };

    private DiagnosticStatusKind _settingsSaveKind;
    public DiagnosticStatusKind SettingsSaveKind
    {
        get => _settingsSaveKind;
        private set => SetProperty(ref _settingsSaveKind, value);
    }

    private void SaveAppSettings()
    {
        if (_isLoadingConfiguration)
        {
            return;
        }

        try
        {
            _settingsRepository.Save(CaptureAppSettings(Paths));
            SettingsSaveKind = DiagnosticStatusKind.Success;
        }
        catch (Exception ex) when (ConfigurationSnapshotLoader.IsConfigurationException(ex))
        {
            // 保存失败只在设置页提示，不能中断设备操作或覆盖正在显示的刷写状态。
            SettingsSaveKind = DiagnosticStatusKind.Error;
        }
    }

    private async Task SaveStartupSettingsAsync(AppConfigurationPaths paths, CancellationToken cancellationToken)
    {
        var settings = CaptureAppSettings(paths);
        try
        {
            await Task.Run(() => new JsonAppSettingsRepository(paths).Save(settings), cancellationToken);
            SettingsSaveKind = DiagnosticStatusKind.Success;
        }
        catch (Exception ex) when (ConfigurationSnapshotLoader.IsConfigurationException(ex))
        {
            SettingsSaveKind = DiagnosticStatusKind.Error;
        }
    }

    internal void RefreshProjectFileStatuses()
    {
        var draft = DraftBootConfig is not null ? DraftProject : null;
        ConfigurationSnapshotLoader.ReadProjectFileStatuses(
            Projects.Where(project => !ReferenceEquals(project, draft)),
            BootRepository, FirmwareLoader, CancellationToken.None);
        draft?.RefreshFirmwareFileStatuses(DraftBootConfig, FirmwareLoader);
        ProjectListChanged?.Invoke();
    }

    internal async Task RescanAlgorithmsAsync(CancellationToken cancellationToken)
    {
        // 只刷新目录和流程中的算法选项，避免重新载入项目并丢弃当前编辑内容。
        var root = ScriptRootText;
        var algorithms = await Task.Run(() =>
        {
            if (!Directory.Exists(root))
            {
                throw new DirectoryNotFoundException(root);
            }
            return ConfigurationSnapshotLoader.ReadAlgorithms(root, cancellationToken);
        }, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        ApplyAlgorithms(algorithms);
        ConfigurationChanged?.Invoke();
    }

    private void ApplyAlgorithms(IReadOnlyList<AlgorithmConfigRow> algorithms)
    {
        AlgorithmRows.Clear();
        foreach (var row in algorithms)
        {
            AlgorithmRows.Add(row);
        }
        OnPropertyChanged(nameof(AlgorithmCatalogText));
    }

    private static void CopyDirectoryMissing(string sourceDirectory, string destinationDirectory, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(sourceDirectory))
        {
            return;
        }

        foreach (var sourceFile in Directory.EnumerateFiles(sourceDirectory, "*.*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relativePath = Path.GetRelativePath(sourceDirectory, sourceFile);
            CopyFileIfMissing(sourceFile, Path.Combine(destinationDirectory, relativePath));
        }
    }

    private static void CopyFileIfMissing(string sourcePath, string destinationPath)
    {
        if (!File.Exists(sourcePath) || File.Exists(destinationPath))
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        File.Copy(sourcePath, destinationPath);
    }

    internal BaudRateSelectionMode GetBaudRateSelectionMode() => _adapter.GetBaudRateSelectionMode();

    internal void ApplyDetectedDeviceInfo(CanDeviceInfo? info)
    {
        if (info is null)
        {
            return;
        }

        DetectedCanDeviceInfo = info;
        SelectedCanChannel = _adapter.ResetCanChannels(info.ChannelCount);
    }

    internal static string ValidateProjects(IEnumerable<ProjectConfigEntry> projects)
    {
        var projectList = projects.ToList();
        var issues = new List<string>();
        foreach (var project in projectList)
        {
            if (string.IsNullOrWhiteSpace(project.ProjectName))
            {
                issues.Add("Project name cannot be empty.");
            }

            if (!string.Equals(project.CanProtocol, "CAN", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(project.CanProtocol, "CANFD", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add($"项目 {project.ProjectName}：CAN 协议必须为 CAN 或 CANFD。");
            }

            if (string.IsNullOrWhiteSpace(project.BootConfigFile))
            {
                issues.Add($"Project {project.ProjectName}: boot config is empty.");
            }
        }

        issues.AddRange(projectList.GroupBy(project => project.ProjectName, StringComparer.OrdinalIgnoreCase)
            .Where(group => !string.IsNullOrWhiteSpace(group.Key) && group.Count() > 1)
            .Select(group => $"Duplicate project name: {group.Key}"));
        return string.Join(Environment.NewLine, issues.Distinct());
    }

    internal void RefreshProjectFileStatus(ProjectConfigEntry project)
    {
        if (string.IsNullOrWhiteSpace(project.BootConfigFile))
        {
            project.RefreshFirmwareFileStatuses(null, FirmwareLoader, "项目未配置 BOOT 配置文件。");
            return;
        }

        try
        {
            project.RefreshFirmwareFileStatuses(
                BootRepository.Load(project.BootConfigFile),
                FirmwareLoader);
        }
        catch (Exception ex)
        {
            project.RefreshFirmwareFileStatuses(null, FirmwareLoader, ex.Message);
        }
    }

    internal static bool RequiresDownloadStep(BootConfig bootConfig, FlashStepKind expectedKind)
    {
        return bootConfig.Flow.Any(step =>
            FlashStepTypes.TryParse(step.StepType, out var kind) && kind == expectedKind);
    }

    internal void SaveNewBootConfigAndProjects(string configFileName, BootConfig config)
    {
        var targetPath = Path.Combine(FlowConfigDirectory, configFileName);
        if (File.Exists(targetPath))
        {
            throw new IOException($"配置文件已存在：{targetPath}");
        }

        try
        {
            BootRepository.Save(configFileName, config);
            ProjectRepository.SaveAll(Projects);
        }
        catch
        {
            try
            {
                File.Delete(targetPath);
            }
            catch (Exception rollbackException)
            {
                Log.AppendLog($"Project creation rollback failed: {rollbackException.Message}",
                    SelectedProject?.ProjectName, kind: DiagnosticStatusKind.Error);
            }

            throw;
        }
    }

    internal void AddBootConfigFile(string configFileName)
    {
        if (BootConfigFiles.Contains(configFileName, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        var insertIndex = 0;
        while (insertIndex < BootConfigFiles.Count
               && StringComparer.OrdinalIgnoreCase.Compare(BootConfigFiles[insertIndex], configFileName) < 0)
        {
            insertIndex++;
        }

        BootConfigFiles.Insert(insertIndex, configFileName);
    }

    internal bool BootConfigReferencesSameFile(string configReference, string configFileName)
    {
        if (string.IsNullOrWhiteSpace(configReference))
        {
            return false;
        }

        var existingPath = Path.IsPathRooted(configReference)
            ? configReference
            : Path.Combine(FlowConfigDirectory, configReference);
        var targetPath = Path.Combine(FlowConfigDirectory, configFileName);
        return string.Equals(
            Path.GetFullPath(existingPath),
            Path.GetFullPath(targetPath),
            StringComparison.OrdinalIgnoreCase);
    }

    private static int NormalizeLogRetentionDays(int? days)
    {
        return Math.Clamp(days.GetValueOrDefault(DefaultLogRetentionDays), MinimumLogRetentionDays, MaximumLogRetentionDays);
    }

    private static int NormalizeLogMaxFileSizeMb(int? sizeMb)
    {
        return Math.Clamp(sizeMb.GetValueOrDefault(DefaultLogMaxFileSizeMb), MinimumLogMaxFileSizeMb, MaximumLogMaxFileSizeMb);
    }

    private static bool IsLogFileLocationAvailable(string path)
    {
        if (File.Exists(path))
        {
            return true;
        }

        var directory = Path.GetDirectoryName(path);
        return !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory);
    }
}
