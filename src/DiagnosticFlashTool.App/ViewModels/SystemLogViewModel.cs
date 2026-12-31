using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using DiagnosticFlashTool.App.Utilities;

namespace DiagnosticFlashTool.App.ViewModels;

public sealed class SystemLogViewModel : ObservableObject
{
    public WorkspaceViewModel Workspace { get; }
    public Action<Exception> ReportError => Workspace.HandleCommandException;
    public RelayCommand NavigateToLogSettingsCommand { get; internal set; } = null!;

    internal SystemLogViewModel(WorkspaceViewModel workspace)
    {
        Workspace = workspace;
        InitializeSystemLogCommands();
        LogEntries.CollectionChanged += OnLogEntriesChanged;
        workspace.CommandsChanged += () =>
        {
            OpenLogFileCommand.RaiseCanExecuteChanged();
            ToggleLogPauseCommand.RaiseCanExecuteChanged();
            ClearLogCommand.RaiseCanExecuteChanged();
            ExportLogCommand.RaiseCanExecuteChanged();
        };
        workspace.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(Workspace.SelectedProject) or nameof(Workspace.IsProjectWorkspace))
            {
                RefreshWorkspaceLogs();
            }
            if (args.PropertyName == nameof(Workspace.ConfigurationError))
            {
                OnPropertyChanged(nameof(LatestLogText));
            }
        };
    }

    private const int MaxLogEntries = 1000;
    private SystemLogEntry[]? _pausedEntries;
    private DateTime _earliestMatch = DateTime.MaxValue;
    private int _displayTotal;
    private string _selectedLogLevelFilter = "全部";
    private string _selectedLogTimeRangeFilter = "全部";
    private string _logSearchText = string.Empty;
    private SystemLogEntry? _latestLogEntry;
    public ObservableCollection<LogLevelFilter> LogLevelFilters { get; } =
    [
        new(null), new(DiagnosticStatusKind.Neutral), new(DiagnosticStatusKind.Success),
        new(DiagnosticStatusKind.Running), new(DiagnosticStatusKind.Warning), new(DiagnosticStatusKind.Error)
    ];
    public ObservableCollection<string> LogTimeRangeFilters { get; } = ["全部", "最近1小时", "今天", "最近24小时", "最近7天"];
    public ObservableCollection<SystemLogEntry> LogEntries { get; } = [];
    public ObservableCollection<SystemLogEntry> FilteredLogEntries { get; } = [];

    public string SelectedLogLevelFilter
    {
        get => _selectedLogLevelFilter;
        set
        {
            if (SetProperty(ref _selectedLogLevelFilter, value))
            {
                ApplyLogFilters();
            }
        }
    }

    public string LogSearchText
    {
        get => _logSearchText;
        set
        {
            if (SetProperty(ref _logSearchText, value))
            {
                ApplyLogFilters();
            }
        }
    }

    public string SelectedLogTimeRangeFilter
    {
        get => _selectedLogTimeRangeFilter;
        set
        {
            if (SetProperty(ref _selectedLogTimeRangeFilter, value))
            {
                ApplyLogFilters();
            }
        }
    }

    public bool IsLogPaused => _pausedEntries is not null;
    public string LogScopeText => IsLogPaused ? "本次运行记录 · 已暂停" : "本次运行记录";
    public string LogPauseActionText => IsLogPaused ? "继续" : "暂停";
    public string LogPauseHintText => IsLogPaused ? "继续显示最新日志" : "暂停显示，后台仍会记录新日志";
    public string LogFilterSummaryText => $"显示 {FilteredLogEntries.Count} / {_displayTotal} 条";

    public string LogEmptyStateText => _displayTotal > 0
        ? "没有符合筛选条件的日志"
        : IsLogPaused ? "已暂停显示日志" : "暂无操作日志";

    public string LogEmptyStateHintText => _displayTotal > 0
        ? "调整级别、关键词或时间范围后再试。"
        : IsLogPaused ? "点击“继续”查看最新记录。" : "连接设备、加载配置或执行刷写后，运行记录将显示在这里。";

    public SystemLogEntry? LatestLogEntry
    {
        get => _latestLogEntry;
        private set => SetProperty(ref _latestLogEntry, value);
    }

    public bool HasLogEntries => WorkspaceLogEntries.Count > 0;
    public string LatestLogText => LatestLogEntry?.Text ?? Workspace.ConfigurationError ?? "暂无日志";
    public string LogEntryCountText => HasLogEntries ? $"已记录 {WorkspaceLogEntries.Count} 条" : "暂无日志";
    public ObservableCollection<SystemLogEntry> WorkspaceLogEntries { get; } = [];

    private bool LogEntryMatchesWorkspace(SystemLogEntry entry) => !Workspace.IsProjectWorkspace
        || Workspace.SelectedProject is not null
        && string.Equals(entry.ProjectName, Workspace.SelectedProject.ProjectName, StringComparison.OrdinalIgnoreCase);

    public RelayCommand ToggleLogPauseCommand { get; private set; } = null!;
    public RelayCommand ClearLogCommand { get; private set; } = null!;
    public RelayCommand OpenLogFileCommand { get; private set; } = null!;
    public AsyncRelayCommand ExportLogCommand { get; private set; } = null!;

    internal void AppendLog(string message)
    {
        AppendLog(message, Workspace.SelectedProject?.ProjectName);
    }

    internal void AppendLog(string message, string? projectName, string? displayMessage = null, bool flashTask = false,
        DiagnosticStatusKind? kind = null)
    {
        var entry = new SystemLogEntry(DateTime.Now, kind ?? WorkspaceViewModel.ClassifyStatusText(message), message)
        {
            ProjectName = projectName,
            DisplayMessage = displayMessage ?? message
        };
        WorkspaceViewModel.RunOnUi(() =>
        {
            // 按进入界面的顺序编号，筛选和淘汰旧记录时保留原序号。
            var numbered = entry with { Number = (LogEntries.LastOrDefault()?.Number ?? 0) + 1 };
            LogEntries.Add(numbered);
            while (LogEntries.Count > MaxLogEntries)
            {
                LogEntries.RemoveAt(0);
            }
            if (flashTask)
            {
                ProjectFlashLogEntries.Add(numbered);
                if (ProjectFlashLogEntries.Count > MaxLogEntries)
                {
                    ProjectFlashLogEntries.RemoveAt(0);
                }
            }
        });
        WriteLogLine(entry.Text);
    }

    private void OnLogEntriesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // 常规写入只追加或淘汰一行，避免手动阅读时表格丢失选择和滚动位置。
        if (e.Action == NotifyCollectionChangedAction.Add && e.NewStartingIndex == LogEntries.Count - 1
            && e.NewItems is [SystemLogEntry added])
        {
            if (LogEntryMatchesWorkspace(added))
            {
                WorkspaceLogEntries.Add(added);
                UpdateLiveLog(added, adding: true);
            }
        }
        else if (e.Action == NotifyCollectionChangedAction.Remove && e.OldStartingIndex == 0
                 && e.OldItems is [SystemLogEntry removed])
        {
            if (WorkspaceLogEntries.Remove(removed))
            {
                UpdateLiveLog(removed, adding: false);
            }
        }
        else
        {
            RefreshWorkspaceLogs();
        }
    }

    private void UpdateLiveLog(SystemLogEntry entry, bool adding)
    {
        RaiseLogSummaryProperties();
        if (IsLogPaused)
        {
            return;
        }

        var start = GetRangeStart();
        // 相对时间窗口跨过首条匹配记录时，重新核对全部级别，包含当前隐藏的级别。
        if (_earliestMatch < start)
        {
            ApplyLogFilters();
            return;
        }

        _displayTotal = WorkspaceLogEntries.Count;
        if (entry.Timestamp >= start && LogEntryMatchesSearch(entry))
        {
            foreach (var level in LogLevelFilters)
            {
                if (level.Kind is null || level.Kind == entry.Kind)
                {
                    level.Count += adding ? 1 : -1;
                }
            }
            if (adding && entry.Timestamp < _earliestMatch)
            {
                _earliestMatch = entry.Timestamp;
            }
            if (LogEntryMatchesLevel(entry))
            {
                if (adding)
                {
                    FilteredLogEntries.Add(entry);
                }
                else
                {
                    FilteredLogEntries.Remove(entry);
                }
            }
        }
        RaiseLogListStateProperties();
    }

    private void RefreshWorkspaceLogs()
    {
        WorkspaceLogEntries.Clear();
        foreach (var entry in LogEntries.Where(LogEntryMatchesWorkspace))
        {
            WorkspaceLogEntries.Add(entry);
        }
        RaiseLogSummaryProperties();
        ApplyLogFilters();
    }

    private void ToggleLogPause()
    {
        // 内存日志有滚动上限，暂停时保留独立快照，重新筛选时也不会混入后来写入的记录。
        _pausedEntries = IsLogPaused ? null : LogEntries.ToArray();
        OnPropertyChanged(nameof(IsLogPaused));
        OnPropertyChanged(nameof(LogScopeText));
        OnPropertyChanged(nameof(LogPauseActionText));
        OnPropertyChanged(nameof(LogPauseHintText));
        if (IsLogPaused)
        {
            RaiseLogListStateProperties();
            return;
        }
        ApplyLogFilters();
    }

    private void ApplyLogFilters()
    {
        IReadOnlyList<SystemLogEntry> source = _pausedEntries is null
            ? WorkspaceLogEntries
            : _pausedEntries.Where(LogEntryMatchesWorkspace).ToArray();
        _displayTotal = source.Count;
        var start = GetRangeStart();
        var matches = source.Where(entry => entry.Timestamp >= start && LogEntryMatchesSearch(entry)).ToArray();
        _earliestMatch = matches.Length == 0 ? DateTime.MaxValue : matches.Min(entry => entry.Timestamp);
        foreach (var level in LogLevelFilters)
        {
            level.Count = level.Kind is null ? matches.Length : matches.Count(entry => entry.Kind == level.Kind);
        }

        FilteredLogEntries.Clear();
        foreach (var entry in matches.Where(LogEntryMatchesLevel))
        {
            FilteredLogEntries.Add(entry);
        }

        RaiseLogListStateProperties();
    }

    private bool LogEntryMatchesLevel(SystemLogEntry entry) =>
        SelectedLogLevelFilter == "全部" || entry.LevelText == SelectedLogLevelFilter;

    private bool LogEntryMatchesSearch(SystemLogEntry entry) =>
        string.IsNullOrWhiteSpace(LogSearchText) || entry.Text.Contains(LogSearchText.Trim(), StringComparison.OrdinalIgnoreCase);

    private DateTime GetRangeStart() => SelectedLogTimeRangeFilter switch
    {
        "最近1小时" => DateTime.Now.AddHours(-1),
        "今天" => DateTime.Today,
        "最近24小时" => DateTime.Now.AddDays(-1),
        "最近7天" => DateTime.Now.AddDays(-7),
        _ => DateTime.MinValue
    };

    private void ClearLogs()
    {
        if (IsLogPaused)
        {
            _pausedEntries = [];
        }
        if (Workspace.IsProjectWorkspace)
        {
            foreach (var entry in WorkspaceLogEntries.ToArray())
            {
                LogEntries.Remove(entry);
            }
            ApplyLogFilters();
        }
        else
        {
            LogEntries.Clear();
        }
        ProjectFlashLogEntries.Clear();
    }

    private void OpenLogFile()
    {
        try
        {
            var path = Workspace.ResolveRuntimePath(Workspace.LogFilePath);
            if (!File.Exists(path))
            {
                MessageBox.Show("日志文件不存在。", "打开日志文件", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Workspace.SetStatus("打开日志文件失败", DiagnosticStatusKind.Error);
            AppendLog($"Open log file failed: {ex.Message}");
        }
    }

    private async Task ExportLogAsync(CancellationToken cancellationToken)
    {
        var logDirectory = Path.GetDirectoryName(Workspace.ResolveRuntimePath(Workspace.LogFilePath));
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "导出日志",
            Filter = "日志文件 (*.log)|*.log|文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
            FileName = $"DiagnosticFlashTool_{DateTime.Now:yyyyMMdd_HHmmss}.log",
            DefaultExt = ".log",
            AddExtension = true,
            InitialDirectory = Directory.Exists(logDirectory)
                ? logDirectory
                : Workspace.Paths.RootDirectory
        };

        var lines = SnapshotExportLines();
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            await LogFileExporter.WriteLinesAsync(dialog.FileName, lines, new UTF8Encoding(false), cancellationToken);
            Workspace.SetStatus("日志已导出", DiagnosticStatusKind.Success);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Workspace.SetStatus("导出日志失败，请检查文件占用和目录写入权限", DiagnosticStatusKind.Error);
            AppendLog($"Export log failed: {ex.Message}");
        }
    }

    internal IEnumerable<string> SnapshotExportLines() => FilteredLogEntries.ToArray().Select(entry => entry.Text);

    internal void WriteLogLine(string line)
    {
        if (!Workspace.LogFileEnabled || string.IsNullOrWhiteSpace(Workspace.LogFilePath))
        {
            return;
        }

        var path = Workspace.LogFilePathFullPath;
        var written = false;
        string? issue = null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            RotateLogFileIfNeeded(path);
            File.AppendAllText(path, line + Environment.NewLine);
            written = true;
            CleanupExpiredLogFiles(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // 只更新设置页，避免错误经 AppendLog 再次写入同一个文件。
            issue = written ? "过期日志清理失败" : "日志写入失败";
        }

        Workspace.ReportLogFileIssue(path, issue);
    }

    private void RotateLogFileIfNeeded(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        var maxBytes = (long)Workspace.LogMaxFileSizeMb * 1024 * 1024;
        if (new FileInfo(path).Length < maxBytes)
        {
            return;
        }

        File.Move(path, CreateRotatedLogFilePath(path));
    }

    private void CleanupExpiredLogFiles(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return;
        }

        var cutoff = DateTime.Now.AddDays(-Workspace.LogRetentionDays);
        var prefix = Path.GetFileNameWithoutExtension(path) + "_";
        var extension = GetLogFileExtension(path);
        foreach (var file in Directory.EnumerateFiles(directory, $"{prefix}*{extension}"))
        {
            if (File.GetLastWriteTime(file) < cutoff && IsRotatedLog(Path.GetFileName(file), prefix, extension))
            {
                File.Delete(file);
            }
        }
    }

    private static string CreateRotatedLogFilePath(string path)
    {
        var directory = Path.GetDirectoryName(path)!;
        var fileName = Path.GetFileNameWithoutExtension(path);
        var extension = GetLogFileExtension(path);
        var timestamp = DateTime.Now.ToString(RotationTimestampFormat, CultureInfo.InvariantCulture);
        var rotatedPath = Path.Combine(directory, $"{fileName}_{timestamp}{extension}");

        for (var index = 1; File.Exists(rotatedPath); index++)
        {
            rotatedPath = Path.Combine(directory, $"{fileName}_{timestamp}_{index}{extension}");
        }

        return rotatedPath;
    }

    private const string RotationTimestampFormat = "yyyyMMdd_HHmmss";

    private static bool IsRotatedLog(string name, string prefix, string extension)
    {
        // 通配符还会匹配用户的备份，删除前核对完整的轮转文件名。
        if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            || !name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            || name.Length < prefix.Length + RotationTimestampFormat.Length + extension.Length)
        {
            return false;
        }

        var stamp = name.AsSpan(prefix.Length, RotationTimestampFormat.Length);
        if (!DateTime.TryParseExact(stamp, RotationTimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            return false;
        }

        var suffix = name.AsSpan()[(prefix.Length + stamp.Length)..^extension.Length];
        return suffix.IsEmpty || (suffix.Length > 1 && suffix[0] == '_' && suffix[1] != '0'
            && int.TryParse(suffix[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index > 0);
    }

    private static string GetLogFileExtension(string path)
    {
        var extension = Path.GetExtension(path);
        return string.IsNullOrWhiteSpace(extension) ? ".log" : extension;
    }

    private void RaiseLogSummaryProperties()
    {
        LatestLogEntry = WorkspaceLogEntries.LastOrDefault();
        OnPropertyChanged(nameof(HasLogEntries));
        OnPropertyChanged(nameof(LatestLogText));
        OnPropertyChanged(nameof(LogEntryCountText));
        ClearLogCommand.RaiseCanExecuteChanged();
    }

    private void RaiseLogListStateProperties()
    {
        OnPropertyChanged(nameof(LogFilterSummaryText));
        OnPropertyChanged(nameof(LogEmptyStateText));
        OnPropertyChanged(nameof(LogEmptyStateHintText));
        ExportLogCommand.RaiseCanExecuteChanged();
    }

    private void InitializeSystemLogCommands()
    {
        ToggleLogPauseCommand = Workspace.CreateCommand(ToggleLogPause);
        ClearLogCommand = Workspace.CreateCommand(ClearLogs, () => HasLogEntries);
        OpenLogFileCommand = Workspace.CreateCommand(OpenLogFile, () => Workspace.LogFileEnabled && (Workspace.IsSystemAdministrator || WorkspaceViewModel.IsFlashProjectsBuild));
        ExportLogCommand = Workspace.CreateAsyncCommand(ExportLogAsync, () => FilteredLogEntries.Count > 0);
    }

    public ObservableCollection<SystemLogEntry> ProjectFlashLogEntries { get; } = [];
}
