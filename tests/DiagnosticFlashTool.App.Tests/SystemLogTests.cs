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
