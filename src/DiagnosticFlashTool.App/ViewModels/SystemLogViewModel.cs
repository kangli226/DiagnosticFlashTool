using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;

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
        workspace.CommandsChanged += OpenLogFileCommand.RaiseCanExecuteChanged;
        workspace.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(Workspace.SelectedProject) or nameof(Workspace.IsProjectWorkspace))
            {
                ApplyLogFilters();
            }
            if (args.PropertyName == nameof(Workspace.ConfigurationError))
            {
                OnPropertyChanged(nameof(LatestLogText));
            }
        };
    }
    private const int MaxLogEntries = 1000;
    private string _selectedLogLevelFilter = "全部";
    private string _selectedLogTimeRangeFilter = "全部";
    private string _logSearchText = string.Empty;
    private SystemLogEntry? _latestLogEntry;
    public ObservableCollection<string> LogLevelFilters { get; } = ["全部", "普通", "成功", "运行", "警告", "错误"];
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

    public string LogFilterSummaryText => $"显示 {FilteredLogEntries.Count} / {WorkspaceLogEntries.Count} 条";

    public string LogEmptyStateText => WorkspaceLogEntries.Count == 0
        ? "暂无操作日志"
        : "没有符合筛选条件的日志";

    public string LogEmptyStateHintText => WorkspaceLogEntries.Count == 0
        ? "连接设备、加载配置或执行刷写后，运行记录将显示在这里。"
        : "调整级别、关键词或时间范围后再试。";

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
    public RelayCommand ClearLogCommand { get; private set; } = null!;
    public RelayCommand OpenLogFileCommand { get; private set; } = null!;
    public RelayCommand ExportLogCommand { get; private set; } = null!;

    internal void AppendLog(string message)
    {
        AppendLog(message, Workspace.SelectedProject?.ProjectName);
    }

    internal void AppendLog(string message, string? projectName, string? displayMessage = null, bool flashTask = false)
    {
        var entry = new SystemLogEntry(DateTime.Now, WorkspaceViewModel.ClassifyStatusText(message), message)
        {
            ProjectName = projectName,
            DisplayMessage = displayMessage ?? message
        };
        WorkspaceViewModel.RunOnUi(() =>
        {
            LogEntries.Add(entry);
            LatestLogEntry = entry;

            while (LogEntries.Count > MaxLogEntries)
            {
                LogEntries.RemoveAt(0);
            }
            if (flashTask)
            {
                ProjectFlashLogEntries.Add(entry);
                if (ProjectFlashLogEntries.Count > MaxLogEntries)
                {
                    ProjectFlashLogEntries.RemoveAt(0);
                }
            }

            ApplyLogFilters();
            RaiseLogSummaryProperties();
        });
        WriteLogLine(entry.Text);
    }

    private void ApplyLogFilters()
    {
        WorkspaceLogEntries.Clear();
        foreach (var entry in LogEntries.Where(LogEntryMatchesWorkspace))
        {
            WorkspaceLogEntries.Add(entry);
        }
        LatestLogEntry = WorkspaceLogEntries.LastOrDefault();
        FilteredLogEntries.Clear();
        foreach (var entry in WorkspaceLogEntries.Where(LogEntryMatchesFilter))
        {
            FilteredLogEntries.Add(entry);
        }

        RaiseLogSummaryProperties();
    }

    private bool LogEntryMatchesFilter(SystemLogEntry entry)
    {
        if (!string.Equals(SelectedLogLevelFilter, "全部", StringComparison.Ordinal)
            && !string.Equals(entry.LevelText, SelectedLogLevelFilter, StringComparison.Ordinal))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(LogSearchText)
            && !entry.Text.Contains(LogSearchText, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return SelectedLogTimeRangeFilter switch
        {
            "最近1小时" => entry.Timestamp >= DateTime.Now.AddHours(-1),
            "今天" => entry.Timestamp.Date == DateTime.Today,
            "最近24小时" => entry.Timestamp >= DateTime.Now.AddDays(-1),
            "最近7天" => entry.Timestamp >= DateTime.Now.AddDays(-7),
            _ => true
        };
    }

    private void ClearLogs()
    {
        foreach (var entry in LogEntries.Where(LogEntryMatchesWorkspace).ToList())
        {
            LogEntries.Remove(entry);
        }
        ProjectFlashLogEntries.Clear();
        ApplyLogFilters();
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

    private void ExportLog()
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

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            File.WriteAllLines(dialog.FileName, FilteredLogEntries.Select(entry => entry.Text));
            Workspace.SetStatus("日志已导出", DiagnosticStatusKind.Success);
        }
        catch (Exception ex)
        {
            Workspace.SetStatus("导出日志失败", DiagnosticStatusKind.Error);
            AppendLog($"Export log failed: {ex.Message}");
        }
    }

    internal void WriteLogLine(string line)
    {
        if (!Workspace.LogFileEnabled || string.IsNullOrWhiteSpace(Workspace.LogFilePath))
        {
            return;
        }

        try
        {
            var path = Workspace.ResolveRuntimePath(Workspace.LogFilePath);
            var directory = Path.GetDirectoryName(path);
            if (string.IsNullOrWhiteSpace(directory))
            {
                return;
            }

            Directory.CreateDirectory(directory);
            RotateLogFileIfNeeded(path);
            File.AppendAllText(path, line + Environment.NewLine);
            CleanupExpiredLogFiles(path);
        }
        catch
        {
            // The in-memory log remains authoritative if file logging is unavailable.
        }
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
        foreach (var file in Directory.EnumerateFiles(directory, GetRotatedLogSearchPattern(path)))
        {
            if (File.GetLastWriteTime(file) < cutoff)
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
        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var rotatedPath = Path.Combine(directory, $"{fileName}_{timestamp}{extension}");

        for (var index = 1; File.Exists(rotatedPath); index++)
        {
            rotatedPath = Path.Combine(directory, $"{fileName}_{timestamp}_{index}{extension}");
        }

        return rotatedPath;
    }

    private static string GetRotatedLogSearchPattern(string path)
    {
        return $"{Path.GetFileNameWithoutExtension(path)}_*{GetLogFileExtension(path)}";
    }

    private static string GetLogFileExtension(string path)
    {
        var extension = Path.GetExtension(path);
        return string.IsNullOrWhiteSpace(extension) ? ".log" : extension;
    }

    private void RaiseLogSummaryProperties()
    {
        OnPropertyChanged(nameof(HasLogEntries));
        OnPropertyChanged(nameof(LatestLogText));
        OnPropertyChanged(nameof(LogEntryCountText));
        RaiseLogListStateProperties();
    }

    private void RaiseLogListStateProperties()
    {
        OnPropertyChanged(nameof(LogFilterSummaryText));
        OnPropertyChanged(nameof(LogEmptyStateText));
        OnPropertyChanged(nameof(LogEmptyStateHintText));
    }

    private void InitializeSystemLogCommands()
    {
        ClearLogCommand = Workspace.CreateCommand(ClearLogs);
        OpenLogFileCommand = Workspace.CreateCommand(OpenLogFile, () => Workspace.LogFileEnabled && (Workspace.IsSystemAdministrator || WorkspaceViewModel.IsFlashProjectsBuild));
        ExportLogCommand = Workspace.CreateCommand(ExportLog);
    }

    public ObservableCollection<SystemLogEntry> ProjectFlashLogEntries { get; } = [];
}
