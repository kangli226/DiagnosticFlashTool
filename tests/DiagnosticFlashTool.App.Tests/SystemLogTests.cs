using System.IO;
using System.Text;
using System.Windows.Threading;
using DiagnosticFlashTool.App.Utilities;
using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Infrastructure.Configuration;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

/// <summary>在隔离的临时目录中验证操作日志页及其文件输出。</summary>
public sealed class SystemLogTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("DiagnosticFlashTool.SystemLog-").FullName;
    private readonly MainViewModel _viewModel;

    public SystemLogTests()
    {
        var previousDirectory = AppConfigurationPaths.TestRootDirectory;
        AppConfigurationPaths.TestRootDirectory = _directory;
        try
        {
            var paths = new AppConfigurationPaths();
            File.WriteAllText(paths.SettingsFilePath, "{\"LogFileEnabled\":false}");
            var bootRepository = new JsonBootConfigRepository(paths);
            bootRepository.Save("first.json", new BootConfig { Name = "项目一" });
            bootRepository.Save("second.json", new BootConfig { Name = "项目二" });
            new JsonProjectConfigRepository(paths).SaveAll(
            [
                new() { ProjectName = "项目一", BootConfigFile = "first.json" },
                new() { ProjectName = "项目二", BootConfigFile = "second.json" }
            ]);
            _viewModel = new MainViewModel();
        }
        finally
        {
            AppConfigurationPaths.TestRootDirectory = previousDirectory;
        }

        Assert.Equal(_directory, _viewModel.Workspace.ApplicationDataDirectory);
        RunOnDispatcher(() => _viewModel.InitializeAsync());
    }

    [Fact]
    public void OperationLog_SettingsShortcutOpensLogSection()
    {
        var group = Assert.Single(_viewModel.ToolNavigationGroups, item => item.Title == "监控与日志");
        Assert.True(group.IsVisible);
        Assert.Contains(group.Pages, page => page.Page == ShellPage.SystemLog && page.Title == "操作日志" && page.IsVisible);

        _viewModel.NavigateToSystemLogCommand.Execute(null);
        Assert.Equal(ShellPage.SystemLog, _viewModel.SelectedShellPage);
        _viewModel.SystemLog.NavigateToLogSettingsCommand.Execute(null);
        Assert.Equal(ShellPage.SystemSettings, _viewModel.SelectedShellPage);
        Assert.Equal(SettingsSection.Log, _viewModel.Settings.SelectedSection);
    }

    [Fact]
    public void SharedLog_ShowsAndClearsAllProjectRecords()
    {
        _viewModel.SystemLog.LogEntries.Clear();
        _viewModel.SystemLog.LogEntries.Add(new(DateTime.Now, DiagnosticStatusKind.Neutral, "项目一的记录") { ProjectName = "项目一" });
        _viewModel.SystemLog.LogEntries.Add(new(DateTime.Now, DiagnosticStatusKind.Error, "项目二的记录") { ProjectName = "项目二" });
        _viewModel.SystemLog.LogEntries.Add(new(DateTime.Now, DiagnosticStatusKind.Neutral, "全局记录"));
        var page = Assert.Single(_viewModel.UdsNavigationItems, item => item.Page == ShellPage.SystemLog);
        Assert.False(_viewModel.NavigateToProjectPage(_viewModel.Workspace.Projects[1], page.PageIndex));
        Assert.True(_viewModel.NavigateToUdsPage(page.PageIndex));
        Assert.False(_viewModel.Workspace.IsProjectWorkspace);
        Assert.True(_viewModel.SystemLog.FilteredLogEntries.Count >= 3);
        Assert.Contains(_viewModel.SystemLog.FilteredLogEntries, entry => entry.Message == "项目一的记录");
        Assert.Contains(_viewModel.SystemLog.FilteredLogEntries, entry => entry.Message == "项目二的记录");
        Assert.Contains(_viewModel.SystemLog.FilteredLogEntries, entry => entry.Message == "全局记录");
        Assert.True(_viewModel.SystemLog.WorkspaceLogEntries.Count >= 3);
        _viewModel.SystemLog.ClearLogCommand.Execute(null);
        Assert.Empty(_viewModel.SystemLog.LogEntries);
        Assert.Empty(_viewModel.SystemLog.FilteredLogEntries);
    }

    [Fact]
    public void LogFileEnabled_NotifiesStatusBeforeRefreshingOpenCommandAndSaving()
    {
        var workspace = _viewModel.Workspace;
        workspace.SelectedUserRole = "系统管理员";
        workspace.LogFilePath = "operation.log";
        var settings = new JsonAppSettingsRepository(workspace.Paths);
        var open = _viewModel.SystemLog.OpenLogFileCommand;
        var changes = TrackLogFileNotifications();
        var canOpen = open.CanExecute(null);
        bool? savedWhenNotified = null;
        Assert.False(canOpen);
        open.CanExecuteChanged += OnOpenCommandChanged;

        foreach (var enabled in new[] { true, false })
        {
            changes.Clear();
            var wasEnabled = workspace.LogFileEnabled;
            workspace.LogFileEnabled = enabled;

            Assert.Equal(new[]
            {
                nameof(workspace.LogFileEnabled), nameof(workspace.LogFileStatusText),
                nameof(workspace.LogFileStatusKind), nameof(workspace.LogFilePathDisplay),
                nameof(_viewModel.SystemLog.OpenLogFileCommand)
            }, changes);
            Assert.Equal(enabled, canOpen);
            Assert.Equal(wasEnabled, savedWhenNotified);
            Assert.Equal(enabled, settings.Load(allowLegacy: false).Settings?.LogFileEnabled);
            Assert.Equal(enabled ? DiagnosticStatusKind.Success : DiagnosticStatusKind.Neutral, workspace.LogFileStatusKind);

            changes.Clear();
            workspace.LogFileEnabled = enabled;
            Assert.Empty(changes);
        }
        open.CanExecuteChanged -= OnOpenCommandChanged;

        void OnOpenCommandChanged(object? sender, EventArgs args)
        {
            changes.Add(nameof(_viewModel.SystemLog.OpenLogFileCommand));
            canOpen = open.CanExecute(null);
            savedWhenNotified = settings.Load(allowLegacy: false).Settings?.LogFileEnabled;
        }
    }

    [Fact]
    public void LogFilePath_NotifiesFileNameAndFullPathAndPersistsRelativePath()
    {
        var workspace = _viewModel.Workspace;
        workspace.LogFilePath = "operation.log";
        workspace.LogFileEnabled = true;
        var changes = TrackLogFileNotifications();
        var path = Path.Combine("missing", "new.log");

        workspace.LogFilePath = path;

        Assert.Equal(new[]
        {
            nameof(workspace.LogFilePath), nameof(workspace.LogFileStatusPathText),
            nameof(workspace.LogFileStatusText), nameof(workspace.LogFileStatusKind),
            nameof(workspace.LogFilePathDisplay), nameof(workspace.LogFilePathFullPath)
        }, changes);
        Assert.Equal(DiagnosticStatusKind.Warning, workspace.LogFileStatusKind);
        Assert.Equal("文件日志：路径不存在", workspace.LogFileStatusText);
        Assert.Equal("new.log", workspace.LogFileStatusPathText);
        Assert.Equal("路径缺失 · new.log", workspace.LogFilePathDisplay);
        Assert.Equal(Path.Combine(_directory, path), workspace.LogFilePathFullPath);
        var settings = new JsonAppSettingsRepository(workspace.Paths).Load(allowLegacy: false).Settings;
        Assert.Equal(path, settings?.LogFilePath);

        changes.Clear();
        workspace.LogFilePath = path;
        Assert.Empty(changes);
    }

    [Fact]
    public void RefreshProjects_NotifiesLogStatusAndFullPathWhenDirectoryBecomesAvailable()
    {
        var workspace = _viewModel.Workspace;
        workspace.LogFilePath = Path.Combine("archive", "operation.log");
        workspace.LogFileEnabled = true;
        Assert.Equal(DiagnosticStatusKind.Warning, workspace.LogFileStatusKind);
        // 仅改变磁盘上的目录状态，避免路径赋值本身触发通知。
        Directory.CreateDirectory(Path.Combine(_directory, "archive"));
        var changes = TrackLogFileNotifications();

        Assert.True(workspace.RefreshProjectsCommand.CanExecute(null));
        workspace.RefreshProjectsCommand.Execute(null);

        Assert.Null(workspace.ConfigurationError);
        Assert.Equal(new[]
        {
            nameof(workspace.LogFileStatusText), nameof(workspace.LogFileStatusKind),
            nameof(workspace.LogFilePathDisplay), nameof(workspace.LogFilePathFullPath)
        }, changes);
        Assert.Equal(DiagnosticStatusKind.Success, workspace.LogFileStatusKind);
        Assert.Equal("文件日志：已开启", workspace.LogFileStatusText);
        Assert.Equal("operation.log", workspace.LogFilePathDisplay);
        Assert.Equal(Path.Combine(_directory, "archive", "operation.log"), workspace.LogFilePathFullPath);
    }

    [Fact]
    public void OperationLog_AppendsWithoutRotatingOneByteBelowSizeLimit()
    {
        var (log, path) = OpenFileLog();
        _viewModel.Workspace.LogMaxFileSizeMb = 1;
        // 轮转依据是追加前的字节数，即使本次写入会跨过上限。
        var previousContent = new string('x', 1024 * 1024 - 1);
        File.WriteAllText(path, previousContent);

        log.AppendLog("继续追加", "7107");

        var entry = Assert.Single(log.LogEntries);
        Assert.Equal(previousContent + entry.Text + Environment.NewLine, File.ReadAllText(path));
        Assert.Empty(Directory.EnumerateFiles(_directory, "operation_*.log"));
    }

    [Fact]
    public void OperationLog_RotatesAtSizeLimitAndStartsNewFileWithNextEntry()
    {
        var (log, path) = OpenFileLog();
        _viewModel.Workspace.LogMaxFileSizeMb = 1;
        var previousContent = new string('x', 1024 * 1024);
        File.WriteAllText(path, previousContent);

        log.AppendLog("轮转后的首条记录", "7107");

        var rotatedPath = Assert.Single(Directory.EnumerateFiles(_directory, "operation_*.log"));
        Assert.Equal(previousContent, File.ReadAllText(rotatedPath));
        var entry = Assert.Single(log.LogEntries);
        Assert.Equal(entry.Text + Environment.NewLine, File.ReadAllText(path));
    }

    [Theory]
    [InlineData("operation", 14, false)]
    [InlineData("operation", 2, true)]
    [InlineData("other", 14, true)]
    public void OperationLog_CleansUpRotatedFilesByPrefixAndLastWriteTime(
        string prefix, int ageInDays, bool shouldKeep)
    {
        var (log, path) = OpenFileLog();
        _viewModel.Workspace.LogRetentionDays = 7;
        // 固定文件名中的时间戳，只改变最后写入时间来检验保留期限。
        var rotatedPath = Path.Combine(_directory, $"{prefix}_20200101_000000.log");
        File.WriteAllText(rotatedPath, "历史记录");
        File.SetLastWriteTime(rotatedPath, DateTime.Now.AddDays(-ageInDays));

        log.AppendLog("触发清理", "7107");

        var entry = Assert.Single(log.LogEntries);
        Assert.Equal(entry.Text + Environment.NewLine, File.ReadAllText(path));
        if (shouldKeep)
        {
            Assert.Equal("历史记录", File.ReadAllText(rotatedPath));
        }
        else
        {
            Assert.False(File.Exists(rotatedPath));
        }
    }

    [Theory]
    [InlineData("backup", true)]
    [InlineData("20250229_235959", true)]
    [InlineData("20240229_240000", true)]
    [InlineData("20240229_235959_0", true)]
    [InlineData("20240229_235959_01", true)]
    [InlineData("20240229_235959_1_copy", true)]
    [InlineData("20240229_235959_12", false)]
    public void OperationLog_OnlyDeletesExpiredRotationNames(string suffix, bool keep)
    {
        var (log, _) = OpenFileLog();
        _viewModel.Workspace.LogRetentionDays = 7;
        var file = Path.Combine(_directory, $"operation_{suffix}.log");
        File.WriteAllText(file, "历史记录");
        File.SetLastWriteTime(file, DateTime.Now.AddDays(-14));

        log.AppendLog("触发清理", "7107");

        Assert.Equal(keep, File.Exists(file));
    }

    [Fact]
    public void OperationLog_DisconnectDoesNotMaskErrorsOrWarnings()
    {
        var log = OpenEmptyLog();
        log.AppendLog("CAN 已断开。");
        log.AppendLog("断开设备失败");
        log.AppendLog("Disconnected after timeout");
        log.AppendLog("取消断开设备");
        log.AppendLog("Disconnected");
        _viewModel.Workspace.HandleCommandException(new IOException("已断开"));

        log.SelectedLogLevelFilter = "错误";
        Assert.Equal(3, log.FilteredLogEntries.Count);
        Assert.Contains(log.FilteredLogEntries, entry => entry.Message == "断开设备失败");
        Assert.Contains(log.FilteredLogEntries, entry => entry.Message == "Disconnected after timeout");
        Assert.Contains(log.FilteredLogEntries, entry => entry.Message.Contains("命令执行失败"));
        Assert.Equal(2, log.LogEntries.Count(entry => entry.Kind == DiagnosticStatusKind.Neutral));
        Assert.Equal("取消断开设备", Assert.Single(log.LogEntries, entry => entry.Kind == DiagnosticStatusKind.Warning).Message);
    }

    [Theory]
    [InlineData(false, "写入失败")]
    [InlineData(true, "清理失败")]
    public void OperationLog_ShowsFileFailureOnceAndClearsAfterRecovery(bool cleanup, string issue)
    {
        var (log, path) = OpenFileLog();
        var workspace = _viewModel.Workspace;
        workspace.LogRetentionDays = 7;
        var blocked = cleanup ? Path.Combine(_directory, "operation_20250101_000000.log") : path;
        File.WriteAllText(blocked, "原内容");
        File.SetLastWriteTime(blocked, DateTime.Now.AddDays(-14));
        var changes = TrackLogFileNotifications();
        var status = workspace.StatusText;

        using (File.Open(blocked, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            log.AppendLog("第一次写入");
            log.AppendLog("第二次写入");

            Assert.Equal(2, log.LogEntries.Count);
            Assert.Equal(status, workspace.StatusText);
            Assert.Equal(DiagnosticStatusKind.Warning, workspace.LogFileStatusKind);
            Assert.Contains(issue, workspace.LogFileStatusText);
            Assert.Contains(issue, workspace.LogFilePathDisplay);
            Assert.Contains("operation.log", workspace.LogFilePathDisplay);
            Assert.Equal(1, changes.Count(name => name == nameof(workspace.LogFileStatusText)));
            Assert.Equal(cleanup, File.ReadAllText(path).Contains("第二次写入"));
        }

        log.AppendLog("恢复写入");
        Assert.Equal(DiagnosticStatusKind.Success, workspace.LogFileStatusKind);
        Assert.Equal("operation.log", workspace.LogFilePathDisplay);
        Assert.Contains("恢复写入", File.ReadAllText(path));
        Assert.Equal(3, log.LogEntries.Count);
        if (cleanup)
        {
            Assert.False(File.Exists(blocked));
        }
    }

    [Fact]
    public void OperationLog_CountsRespectSearchAndTimeButIncludeOtherLevels()
    {
        var log = OpenEmptyLog();
        log.AppendLog("Flow loaded", "7107");
        log.AppendLog("Handshake OK", "7107");
        log.AppendLog("running", "7107");
        log.AppendLog("warning", "7107");
        log.AppendLog("CRC failed", "7107");
        log.AppendLog("CRC failed", "7117");
        log.LogEntries.Add(new(DateTime.Now.AddDays(-2), DiagnosticStatusKind.Error, "旧记录") { ProjectName = "7107" });

        log.LogSearchText = " 7107 ";
        log.SelectedLogTimeRangeFilter = "最近24小时";
        log.SelectedLogLevelFilter = "错误";

        Assert.Equal(new[] { 5, 1, 1, 1, 1, 1 }, log.LogLevelFilters.Select(level => level.Count));
        Assert.Equal(5, Assert.Single(log.FilteredLogEntries).Number);
        Assert.Equal("显示 1 / 7 条", log.LogFilterSummaryText);
        log.LogSearchText = "cRc";
        Assert.Equal(2, log.FilteredLogEntries.Count);
        log.SelectedLogLevelFilter = "成功";
        Assert.Empty(log.FilteredLogEntries);
        Assert.False(log.ExportLogCommand.CanExecute(null));
        Assert.True(log.ClearLogCommand.CanExecute(null));
        Assert.Equal(2, log.LogLevelFilters[0].Count);
    }

    [Fact]
    public void OperationLog_PauseFreezesDisplayAndKeepsLiveStatusAndFile()
    {
        var log = OpenEmptyLog();
        var path = Path.Combine(_directory, "operation.log");
        _viewModel.Workspace.LogFilePath = path;
        _viewModel.Workspace.LogFileEnabled = true;
        log.AppendLog("运行中", "7107");
        log.ToggleLogPauseCommand.Execute(null);
        log.AppendLog("操作失败", "7107");

        Assert.True(log.IsLogPaused);
        Assert.Equal("显示 1 / 1 条", log.LogFilterSummaryText);
        Assert.Contains("操作失败", log.LatestLogText);
        Assert.Contains("操作失败", File.ReadAllText(path));
        log.SelectedLogLevelFilter = "错误";
        Assert.Empty(log.FilteredLogEntries);
        Assert.Equal(0, log.LogLevelFilters.Single(level => level.Kind == DiagnosticStatusKind.Error).Count);
        log.ToggleLogPauseCommand.Execute(null);
        Assert.Equal("操作失败", Assert.Single(log.FilteredLogEntries).Message);
        Assert.Equal("显示 1 / 2 条", log.LogFilterSummaryText);

        log.ToggleLogPauseCommand.Execute(null);
        log.AppendLog("等待响应", "7107");
        var saved = File.ReadAllText(path);
        log.ClearLogCommand.Execute(null);
        Assert.False(log.ClearLogCommand.CanExecute(null));
        Assert.False(log.ExportLogCommand.CanExecute(null));
        Assert.Equal(saved, File.ReadAllText(path));
        Assert.All(log.LogLevelFilters, level => Assert.Equal(0, level.Count));
        log.AppendLog("新记录", "7107");
        log.SelectedLogLevelFilter = "全部";
        Assert.Empty(log.FilteredLogEntries);
        log.ToggleLogPauseCommand.Execute(null);
        Assert.Equal("新记录", Assert.Single(log.FilteredLogEntries).Message);
    }

    [Fact]
    public void OperationLog_PausedRecordsSurviveEvictionAndResumeUsesRetainedHistory()
    {
        var log = OpenEmptyLog();
        log.AppendLog("启动失败");
        log.ToggleLogPauseCommand.Execute(null);
        for (var i = 0; i < 1000; ++i)
        {
            log.AppendLog($"运行中 {i}");
        }
        log.LogSearchText = "失败";
        Assert.Equal(1, Assert.Single(log.FilteredLogEntries).Number);
        log.ToggleLogPauseCommand.Execute(null);
        Assert.Empty(log.FilteredLogEntries);
        log.LogSearchText = "";
        log.AppendLog("完成");
        Assert.Equal(1000, log.FilteredLogEntries.Count);
        Assert.Equal(3, log.FilteredLogEntries[0].Number);
        Assert.Equal(1002, log.FilteredLogEntries[^1].Number);
        Assert.Equal(new[] { 1000, 0, 1, 999, 0, 0 }, log.LogLevelFilters.Select(level => level.Count));
    }

    [Fact]
    public async Task OperationLog_ExportKeepsOriginalFilteredTextAndCancellationPreservesFile()
    {
        var log = OpenEmptyLog();
        log.AppendLog("CRC failed", "7107", "简短提示");
        log.AppendLog("完成", "7107");
        log.SelectedLogLevelFilter = "错误";
        var original = Assert.Single(log.FilteredLogEntries).Text;
        var lines = log.SnapshotExportLines();
        log.AppendLog("other error");
        log.ClearLogCommand.Execute(null);

        var path = Path.Combine(_directory, "filtered.log");
        await LogFileExporter.WriteLinesAsync(path, lines, new UTF8Encoding(false), CancellationToken.None);
        Assert.Equal(original, Assert.Single(File.ReadAllLines(path)));
        Assert.Contains("CRC failed", original);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            LogFileExporter.WriteLinesAsync(path, ["新记录"], Encoding.UTF8, new CancellationToken(canceled: true)));
        Assert.Equal(original, Assert.Single(File.ReadAllLines(path)));
    }

    private List<string> TrackLogFileNotifications()
    {
        var changes = new List<string>();
        _viewModel.Workspace.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is { } name && name.StartsWith("LogFile", StringComparison.Ordinal))
            {
                changes.Add(name);
            }
        };
        return changes;
    }

    private (SystemLogViewModel Log, string Path) OpenFileLog()
    {
        var log = OpenEmptyLog();
        var path = Path.Combine(_directory, "operation.log");
        _viewModel.Workspace.LogFilePath = path;
        _viewModel.Workspace.LogFileEnabled = true;
        return (log, path);
    }

    private SystemLogViewModel OpenEmptyLog()
    {
        _viewModel.NavigateToSystemLogCommand.Execute(null);
        Assert.Equal(ShellPage.SystemLog, _viewModel.SelectedShellPage);
        var log = _viewModel.SystemLog;
        log.ClearLogCommand.Execute(null);
        Assert.Empty(log.LogEntries);
        return log;
    }

    // 初始化和释放涉及 WPF 集合视图，异步延续需要回到创建视图的线程。
    private static void RunOnDispatcher(Func<Task> action)
    {
        var previousContext = SynchronizationContext.Current;
        var dispatcher = Dispatcher.CurrentDispatcher;
        var frame = new DispatcherFrame();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
        try
        {
            var completion = RunAsync();
            if (!completion.IsCompleted)
            {
                Dispatcher.PushFrame(frame);
            }
            completion.GetAwaiter().GetResult();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previousContext);
        }

        async Task RunAsync()
        {
            try
            {
                await action();
            }
            finally
            {
                frame.Continue = false;
            }
        }
    }

    public void Dispose()
    {
        RunOnDispatcher(() => _viewModel.DisposeAsync().AsTask());
        Directory.Delete(_directory, recursive: true);
    }
}
