using System.IO;
using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Infrastructure.Configuration;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

public sealed class AlgorithmConfigTests : IAsyncLifetime
{
    private readonly string _root = Directory.CreateTempSubdirectory("DiagnosticFlashTool.Algorithms-").FullName;
    private readonly WorkspaceViewModel _workspace;
    private readonly ScriptCatalogViewModel _page;
    private readonly FlowConfigViewModel _flow;

    public AlgorithmConfigTests()
    {
        var previous = AppConfigurationPaths.TestRootDirectory;
        AppConfigurationPaths.TestRootDirectory = _root;
        try
        {
            var paths = new AppConfigurationPaths();
            File.WriteAllText(paths.SettingsFilePath, """{"UserRole":"系统管理员","LogFileEnabled":false}""");
            new JsonProjectConfigRepository(paths).SaveAll([new() { ProjectName = "测试项目" }]);
            var configurationLoader = new ConfigurationSnapshotLoader(WorkspaceViewModel.IsFlashProjectsBuild);
            _workspace = new WorkspaceViewModel(configurationLoader);
            _flow = new FlowConfigViewModel(_workspace, new BootFlowValidator(_workspace), (_, _) => UnsavedChangesChoice.Cancel);
            _page = new ScriptCatalogViewModel(_workspace);
        }
        finally
        {
            AppConfigurationPaths.TestRootDirectory = previous;
        }

        AddScript("Security", "aes128_onefunc.lua");
        AddScript("Security", "Sample.lua");
        AddScript("CRC", "CRC32.lua");
        AddScript("CRC", "CRC16_DNP.lua");
    }

    public Task InitializeAsync() => _workspace.InitializeAsync();

    [Fact]
    public void Filters_CountMatchesAcrossGroupsAndKeepSourceDetails()
    {
        Assert.Equal(new[] { 5, 3, 2 }, _page.Filters.Select(f => f.Count));
        var builtin = Assert.Single(_page.AlgorithmRows, item => !item.Row.IsScript);
        Assert.True(builtin.HasSameName);
        Assert.Null(builtin.OpenDirectoryCommand);
        Assert.Equal("DiagnosticFlashTool.Core", builtin.Row.DisplaySource);
        _page.SearchText = " AES128_OneFunc.LUA ";
        var script = Assert.Single(_page.AlgorithmRows);
        Assert.True(script.HasSameName);
        Assert.NotNull(script.OpenDirectoryCommand);
        Assert.Equal(Path.Combine("Security", "aes128_onefunc.lua"), script.Row.DisplaySource);
        Assert.Equal(Path.Combine(_page.ScriptRootText, script.Row.DisplaySource), script.Row.Source);

        _page.SelectedGroup = "CRC 算法";
        Assert.Empty(_page.AlgorithmRows);
        Assert.Contains("关键词", _page.EmptyText);
        Assert.Equal(new[] { 1, 1, 0 }, _page.Filters.Select(f => f.Count));
        _page.SearchText = "";
        Assert.Equal(2, _page.AlgorithmRows.Count);
        Assert.Equal(5, _workspace.AlgorithmRows.Count);
    }

    [Fact]
    public async Task Rescan_KeepsScriptsOutOfExecutionOptionsWithoutReloadingProjectOrResettingFilters()
    {
        var project = Assert.Single(_workspace.Projects);
        _page.SelectedGroup = "安全算法";
        _page.SearchText = "sample";
        File.Delete(Assert.Single(_page.AlgorithmRows).Row.Source);
        AddScript("Security", "Sample2.lua");
        AddScript("Security", "Sample3.txt");
        await ExecuteAsync(_page.RescanCommand);

        Assert.Equal("Sample2", Assert.Single(_page.AlgorithmRows).Row.Name);
        Assert.Equal("安全算法", _page.SelectedGroup);
        Assert.Equal("sample", _page.SearchText);
        Assert.Same(project, _workspace.SelectedProject);
        Assert.DoesNotContain("Sample2", _flow.FlowSecurityAlgorithmOptions);
        Assert.DoesNotContain("Sample", _flow.FlowSecurityAlgorithmOptions);

        Directory.Move(_page.ScriptRootText, Path.Combine(_root, "unavailable"));
        await ExecuteAsync(_page.RescanCommand);
        Assert.Equal(DiagnosticStatusKind.Error, _page.FeedbackKind);
        Assert.Equal(DiagnosticStatusKind.Warning, _page.ScriptRootKind);
        Assert.Equal("Sample2", Assert.Single(_page.AlgorithmRows).Row.Name);
    }

    [Fact]
    public async Task Test_ReportsRegistrationAndFileReadabilityWithoutRunningLua()
    {
        var builtin = Assert.Single(_page.AlgorithmRows, item => !item.Row.IsScript);
        await ExecuteAsync(builtin.TestCommand);
        Assert.Contains("已注册", _page.Feedback);

        var script = Assert.Single(_page.AlgorithmRows, item => item.Row.Name == "Sample");
        await ExecuteAsync(script.TestCommand);
        Assert.Contains("未执行", _page.Feedback);
        File.WriteAllText(script.Row.Source, "");
        await ExecuteAsync(script.TestCommand);
        Assert.Equal(DiagnosticStatusKind.Warning, _page.FeedbackKind);
        File.Delete(script.Row.Source);
        await ExecuteAsync(script.TestCommand);
        Assert.Equal(DiagnosticStatusKind.Error, _page.FeedbackKind);
        Assert.True(_page.RescanCommand.CanExecute(null));
    }

    [Fact]
    public void Operations_RequireAdministratorAndIdleWorkspace()
    {
        var script = _page.AlgorithmRows.First(item => item.Row.IsScript);
        _workspace.IsBusy = true;
        Assert.False(_page.RescanCommand.CanExecute(null));
        Assert.False(script.TestCommand.CanExecute(null));
        _workspace.IsBusy = false;
        Assert.True(_page.RescanCommand.CanExecute(null));
        _workspace.SelectedUserRole = "普通用户";
        Assert.False(_page.OpenScriptRootCommand.CanExecute(null));
        Assert.False(_page.CopyScriptRootCommand.CanExecute(null));
        Assert.False(script.OpenDirectoryCommand!.CanExecute(null));
        Assert.False(script.CopyNameCommand.CanExecute(null));
        Assert.False(script.TestCommand.CanExecute(null));
    }

    private void AddScript(string group, string name)
    {
        var directory = Directory.CreateDirectory(Path.Combine(_page.ScriptRootText, group));
        File.WriteAllText(Path.Combine(directory.FullName, name), "error('must not run')");
    }

    private static async Task ExecuteAsync(AsyncRelayCommand command)
    {
        Assert.True(command.CanExecute(null));
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnChanged(object? sender, EventArgs args)
        {
            if (!command.IsRunning)
            {
                finished.TrySetResult();
            }
        }

        command.CanExecuteChanged += OnChanged;
        try
        {
            command.Execute(null);
            await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally
        {
            command.CanExecuteChanged -= OnChanged;
        }
    }

    public async Task DisposeAsync()
    {
        await _page.CloseAsync();
        await _workspace.CloseAsync();
        Directory.Delete(_root, recursive: true);
    }
}
