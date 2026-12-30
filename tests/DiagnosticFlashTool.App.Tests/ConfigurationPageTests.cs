using System.IO;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Infrastructure.Configuration;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

public sealed class ConfigurationPageTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("DiagnosticFlashTool.ConfigurationPages-").FullName;
    private readonly MainViewModel _main;
    private WorkspaceViewModel Workspace => _main.Workspace;
    private ProjectConfigViewModel Projects => _main.ProjectConfig;
    private FlowConfigViewModel Flow => _main.FlowConfig;

    public ConfigurationPageTests()
    {
        var previous = AppConfigurationPaths.TestRootDirectory;
        AppConfigurationPaths.TestRootDirectory = _root;
        try
        {
            var paths = new AppConfigurationPaths();
            File.WriteAllText(paths.SettingsFilePath, """
                {"UserRole":"系统管理员","SelectedDeviceType":"Mock","LogFileEnabled":false}
                """);
            var boot = new JsonBootConfigRepository(paths);
            boot.Save("Gateway.json", new BootConfig
            {
                Name = "网关流程",
                Flow = [Step("session.programming", 1), Step("download.driver", 2)]
            });
            boot.Save("Body.json", new BootConfig { Name = "车身流程", Flow = [Step("session.extended", 1)] });
            new JsonProjectConfigRepository(paths).SaveAll([
                new() { ProjectName = "网关 GW", BootConfigFile = "Gateway.json" },
                new() { ProjectName = "车身 BCM", BootConfigFile = "Body.json", CanProtocol = "CANFD" },
                new() { ProjectName = "仪表", BootConfigFile = "Absent.json", CanProtocol = "CANFD" }
            ]);
            _main = new MainViewModel((_, _) => UnsavedChangesChoice.Cancel);
        }
        finally
        {
            AppConfigurationPaths.TestRootDirectory = previous;
        }
        Dispatch(() => _main.InitializeAsync());
        _main.SelectedShellPage = ShellPage.ProjectConfig;
    }

    [Fact]
    public void ProjectFilters_KeepWorkspaceSelectionAndUnsavedEditor()
    {
        var selected = Workspace.SelectedProject;
        Projects.EditProjectCommand.Execute(null);
        Projects.ProjectEditor.ProjectName = "草稿";
        Projects.EditProjectCommand.Execute(null);
        Projects.SelectedGroup = 2;
        Projects.SelectedRow = null;
        Assert.Null(Projects.SelectedRow);
        Assert.Equal(2, Projects.VisibleProjects.Count);
        Projects.SelectedRow = Projects.VisibleProjects[0];
        Projects.NewProjectCommand.Execute(null);
        Assert.True(Projects.IsEditingProject);
        Assert.False(Projects.IsNewProjectDialogVisible);
        Assert.Same(selected, Workspace.SelectedProject);
        Assert.Equal("草稿", Projects.ProjectEditor.ProjectName);
        Assert.Equal("网关 GW", selected!.ProjectName);

        Projects.SearchText = " GATEWAY.json ";
        Assert.True(Projects.NoMatches);
        Assert.Equal(new[] { 1, 1, 0 }, Projects.Filters.Select(filter => filter.Count));
        Projects.ClearFiltersCommand.Execute(null);
        Assert.Same(selected, Projects.SelectedRow!.Project);
        Projects.SearchText = "bcm";
        Assert.Same(Workspace.Projects[1], Assert.Single(Projects.VisibleProjects).Project);
        Assert.Equal(3, Workspace.Projects.Count);
    }

    [Fact]
    public void OnlyErrors_DistinguishesMissingInvalidAndUnneededFilesAndRefreshes()
    {
        Projects.OnlyErrors = true;
        Assert.Equal(new[] { 2, 1, 1 }, Projects.Filters.Select(filter => filter.Count));
        Assert.Equal("缺失", Projects.VisibleProjects[0].Driver.Label);
        Assert.Equal("无需", Projects.VisibleProjects[0].Application.Label);
        Assert.Equal("异常", Projects.VisibleProjects[1].Driver.Label);
        Assert.Contains("BOOT 配置无效", Projects.VisibleProjects[1].Driver.Detail);

        var file = Path.Combine(_root, "driver.bin");
        Workspace.Projects[0].DriveFilePath = file;
        Workspace.RefreshProjectFileStatuses();
        Assert.Equal("缺失", Projects.VisibleProjects[0].Driver.Label);
        File.WriteAllBytes(file, []);
        Workspace.RefreshProjectFileStatuses();
        Assert.Equal("异常", Projects.VisibleProjects[0].Driver.Label);
        File.WriteAllBytes(file, [1, 2, 3]);
        Workspace.RefreshProjectFileStatuses();
        Assert.Equal("仪表", Assert.Single(Projects.VisibleProjects).Project.ProjectName);
        Projects.OnlyErrors = false;
        Assert.Equal("可用", Projects.SelectedRow!.Driver.Label);
    }

    [Fact]
    public void SaveProject_UpdatesFiltersAndSelectionAfterRoleChange()
    {
        Workspace.SelectedUserRole = "普通用户";
        Workspace.SelectedUserRole = "系统管理员";
        _main.SelectedShellPage = ShellPage.ProjectConfig;
        Projects.SearchText = "不存在";
        Projects.NewProjectCommand.Execute(null);
        Projects.ProjectEditor.ProjectName = "新项目";
        Projects.ProjectEditor.BootConfigFile = "Gateway.json";
        Assert.Equal(Path.Combine(Workspace.FlowConfigDirectory, "Gateway.json"), Projects.EditorBootFilePath);
        Assert.True(Projects.ProjectEditor.ShowFirmwareFields);
        Projects.ProjectEditor.BootConfigFile = "Body.json";
        Assert.Equal(Path.Combine(Workspace.FlowConfigDirectory, "Body.json"), Projects.EditorBootFilePath);
        Assert.False(Projects.ProjectEditor.ShowFirmwareFields);
        Projects.SaveProjectEditorCommand.Execute(null);
        Assert.Equal("新项目", Projects.SelectedRow!.Project.ProjectName);
        Assert.Equal(4, Projects.VisibleProjects.Count);
        Projects.EditProjectCommand.Execute(null);
        Projects.ProjectEditor.CanProtocol = "CANFD";
        Projects.SaveProjectEditorCommand.Execute(null);
        Assert.Equal(new[] { 4, 1, 3 }, Projects.Filters.Select(filter => filter.Count));
        Assert.DoesNotContain("IsDriverFileMissing", File.ReadAllText(Workspace.ProjectConfigPath));
        Workspace.RefreshProjectsCommand.Execute(null);
        Assert.Equal("新项目", Projects.SelectedRow!.Project.ProjectName);
    }

    [Fact]
    public void FlowValidation_IdentifiesBadStepAndBlocksSaveUntilCorrected()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        Assert.Equal(DiagnosticStatusKind.Success, Flow.FlowValidationStateKind);
        var download = Flow.FlowRows[1];
        download.IsExecuting = true;
        Assert.Equal(DiagnosticStatusKind.Success, Flow.FlowValidationStateKind);
        download.CrcAlgorithm = "CRC32";
        Assert.Equal(DiagnosticStatusKind.Neutral, Flow.FlowValidationStateKind);
        Flow.SaveFlowCommand.Execute(null);
        Assert.Equal(DiagnosticStatusKind.Error, Flow.FlowValidationStateKind);
        Assert.Contains(Flow.FlowValidationLines, line => line.StepId == 2 && line.Location.Contains(download.Name));
        Assert.True(string.IsNullOrEmpty(Workspace.BootRepository.Load("Gateway.json").Flow[1].CrcAlgorithm));
        var check = FlowStepEditorRow.FromConfig(Step("routine.crc.driver", 3));
        Flow.FlowRows.Add(check);
        check.ExtendText = "0xF2, 0x03, ${driver.crc:u32be}";
        Flow.ValidateFlowCommand.Execute(null);
        Assert.Equal("校验通过", Flow.FlowValidationStatusText);
        check.ExtendText = "0xF2";
        Assert.Equal("尚未校验", Flow.FlowValidationStatusText);
        Assert.Empty(Flow.FlowValidationLines);
        check.ExtendText = "0xF2, 0x03, ${driver.crc:u32be}";
        Flow.SaveFlowCommand.Execute(null);
        Assert.Equal("CRC32", Workspace.BootRepository.Load("Gateway.json").Flow[1].CrcAlgorithm);
    }

    [Fact]
    public void FlowWarnings_AllowSavingAndRefreshFirmwareRequirements()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        Projects.OnlyErrors = true;
        Flow.SelectedFlowStep = Flow.FlowRows[1];
        Flow.DeleteFlowStepCommand.Execute(null);
        Flow.FlowRows.Add(FlowStepEditorRow.FromConfig(Step("security.level1.seed", 2)));
        Flow.SaveFlowCommand.Execute(null);
        Assert.Equal(DiagnosticStatusKind.Warning, Flow.FlowValidationStateKind);
        Assert.Contains(Flow.FlowValidationLines, line => line.IsWarning && line.StepId == 2);
        Assert.Equal("security.level1.seed", Workspace.BootRepository.Load("Gateway.json").Flow[1].TemplateId);
        Assert.Equal("仪表", Assert.Single(Projects.VisibleProjects).Project.ProjectName);
    }

    [Fact]
    public void ParameterColumn_FollowsKeyStepsLegacyParametersAndReload()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        Assert.False(Flow.ShowAlgorithmParameters);
        var key = FlowStepEditorRow.FromConfig(Step("security.level1.key", 3));
        Flow.FlowRows.Add(key);
        Assert.True(Flow.ShowAlgorithmParameters);
        Flow.FlowRows.Remove(key);
        Assert.False(Flow.ShowAlgorithmParameters);
        var row = Flow.FlowRows[0];
        row.AlgorithmParamsText = "legacy";
        Assert.True(Flow.ShowAlgorithmParameters);
        Assert.True(row.HasUnsupportedAlgorithm);
        Workspace.ReloadSelectedFlow();
        Assert.False(Flow.ShowAlgorithmParameters);
        row.ExtendText = "0xFF";
        Assert.Equal("校验通过", Flow.FlowValidationStatusText);
    }

    [Fact]
    public void FlowCommands_RespectSelectionBoundariesBusyAndInvalidBoot()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        Assert.False(Flow.MoveFlowStepUpCommand.CanExecute(null));
        Assert.True(Flow.MoveFlowStepDownCommand.CanExecute(null));
        var first = Flow.SelectedFlowStep!;
        Flow.MoveFlowStepDownCommand.Execute(null);
        Assert.False(Flow.MoveFlowStepDownCommand.CanExecute(null));
        Assert.Same(first, Flow.FlowRows.Last());
        Workspace.IsBusy = true;
        Assert.False(Flow.CanEditNodes);
        Assert.False(Flow.SaveFlowCommand.CanExecute(null));
        Assert.False(Projects.NewProjectCommand.CanExecute(null));
        Flow.MoveFlowStepToIndex(first, 0);
        Assert.Same(first, Flow.FlowRows.Last());
        Workspace.IsBusy = false;
        Flow.MoveFlowStepUpCommand.Execute(null);
        Workspace.SelectedProject = Workspace.Projects.Last();
        Assert.False(Flow.CanEditNodes);
        Assert.False(Flow.AddFlowStepCommand.CanExecute(null));
        Assert.False(Flow.ValidateFlowCommand.CanExecute(null));
        Assert.True(Flow.LoadFlowCommand.CanExecute(null));
        Assert.True(Assert.Single(Flow.FlowValidationLines).IsError);
        Assert.Equal("流程配置", Flow.FlowValidationLines[0].Location);
        Workspace.SelectedProject = null;
        Assert.False(Flow.LoadFlowCommand.CanExecute(null));
        Assert.True(Flow.NewFlowCommand.CanExecute(null));
    }

    private static FlashStepConfig Step(string id, int number) =>
        BuiltInFlowStepTemplateCatalog.FindById(id)!.CreateStep(number);

    private static void Dispatch(Func<Task> action)
    {
        var frame = new DispatcherFrame();
        var completion = Dispatcher.CurrentDispatcher.InvokeAsync(async () =>
        {
            try
            {
                await action();
            }
            finally
            {
                frame.Continue = false;
            }
        }).Task.Unwrap();
        Dispatcher.PushFrame(frame);
        completion.GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        Dispatch(() => _main.DisposeAsync().AsTask());
        Directory.Delete(_root, recursive: true);
    }
}
