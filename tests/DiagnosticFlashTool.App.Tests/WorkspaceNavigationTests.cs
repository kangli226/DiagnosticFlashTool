using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Infrastructure.Configuration;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

/// <summary>验证通用工具的工作区导航与状态联动。</summary>
/// <remarks>
/// 使用临时配置目录创建不同项目，覆盖角色切换、编辑上下文以及关联固件的 Mock 刷写。
/// </remarks>
public sealed class WorkspaceNavigationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "DiagnosticFlashTool.App.Tests", Guid.NewGuid().ToString("N"));
    private readonly AppConfigurationPaths _paths;
    private readonly MainViewModel _viewModel;

    public WorkspaceNavigationTests()
    {
        _paths = new()
        {
            DefaultApplicationDataDirectory = _directory,
            RootDirectory = _directory
        };
        Directory.CreateDirectory(_directory);
        File.WriteAllText(_paths.SettingsFilePath, "{\"LogFileEnabled\":false}");
        var bootRepository = new JsonBootConfigRepository(_paths);
        bootRepository.Save("first.json", new BootConfig { Name = "项目一" });
        bootRepository.Save("second.json", new BootConfig { Name = "项目二" });
        bootRepository.Save("standalone.json", new BootConfig { Name = "独立配置" });
        new JsonProjectConfigRepository(_paths).SaveAll(
        [
            new() { ProjectName = "项目一", BootConfigFile = "first.json", DriveFilePath = "first.bin" },
            new() { ProjectName = "项目二", BootConfigFile = "second.json", DriveFilePath = "second.bin" }
        ]);
        _viewModel = CreateViewModel();
        RunOnDispatcher(() => _viewModel.InitializeAsync());
    }

    [Fact]
    public void Initialization_LoadsProjectsAfterConstruction()
    {
        var viewModel = CreateViewModel();
        Assert.Empty(viewModel.Workspace.Projects);
        Assert.True(viewModel.Workspace.IsBusy);
        Assert.False(viewModel.ProjectFirmwareFlash.Session.ConnectCommand.CanExecute(null));
        Assert.Contains("正在加载", viewModel.StatusBarStateText);

        RunOnDispatcher(async () =>
        {
            var initialization = viewModel.Workspace.InitializeAsync();
            Assert.Same(initialization, viewModel.Workspace.InitializeAsync());
            await initialization;
            Assert.False(viewModel.Workspace.IsBusy);
            Assert.Equal(2, viewModel.Workspace.Projects.Count);
            Assert.Equal("项目一", viewModel.Workspace.SelectedProject?.ProjectName);
            await viewModel.ProjectFirmwareFlash.Session.DisposeAsync();
        });
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[null]")]
    public void InvalidProjectConfig_DoesNotReplaceActivePath(string contents)
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        var before = File.ReadAllText(_paths.SettingsFilePath);
        var project = _viewModel.Workspace.SelectedProject;
        var invalidFile = Path.Combine(_directory, "invalid-projects.json");
        File.WriteAllText(invalidFile, contents);

        RunOnDispatcher(async () =>
        {
            Assert.False(await _viewModel.Workspace.ChangeConfigurationPathAsync(
                WorkspaceViewModel.ConfigurationPathKind.ProjectConfigFile, invalidFile));
            Assert.Same(project, _viewModel.Workspace.SelectedProject);
            Assert.Equal(_paths.ProjectConfigPath, _viewModel.Workspace.ProjectConfigPath);
            Assert.Equal(before, File.ReadAllText(_paths.SettingsFilePath));
            Assert.Equal(DiagnosticStatusKind.Error, _viewModel.Workspace.StatusKind);
        });
    }

    [Fact]
    public void ConfigurationPaths_SwitchAndRestoreFromSavedSettings()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        var projectFile = Path.Combine(_directory, "selected-projects.json");
        File.Copy(_paths.ProjectConfigPath, projectFile);
        var bootDirectory = Directory.CreateDirectory(Path.Combine(_directory, "SelectedBoot")).FullName;
        File.Copy(Path.Combine(_paths.BootConfigDirectory, "first.json"), Path.Combine(bootDirectory, "first.json"));
        var dataDirectory = Path.Combine(_directory, "SelectedData");

        RunOnDispatcher(async () =>
        {
            Assert.True(await _viewModel.Workspace.ChangeConfigurationPathAsync(
                WorkspaceViewModel.ConfigurationPathKind.ProjectConfigFile, projectFile));
            Assert.True(await _viewModel.Workspace.ChangeConfigurationPathAsync(
                WorkspaceViewModel.ConfigurationPathKind.BootConfigDirectory, bootDirectory));
            Assert.True(await _viewModel.Workspace.ChangeConfigurationPathAsync(
                WorkspaceViewModel.ConfigurationPathKind.ApplicationDataDirectory, dataDirectory));
            Assert.Equal(new[] { "first.json" }, _viewModel.Workspace.BootConfigFiles);
            Assert.Equal("项目一", _viewModel.Workspace.SelectedProject?.ProjectName);

            await using var restarted = CreateViewModel();
            await restarted.InitializeAsync();
            Assert.Equal(dataDirectory, restarted.Workspace.ApplicationDataDirectory);
            Assert.Equal(projectFile, restarted.Workspace.ProjectConfigPath);
            Assert.Equal(bootDirectory, restarted.Workspace.FlowConfigDirectory);
            Assert.Equal("项目一", restarted.Workspace.SelectedProject?.ProjectName);
        });
    }

    [Fact]
    public void BootDirectoryWithInvalidReferencedConfig_DoesNotReplaceActivePath()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        var candidate = Directory.CreateDirectory(Path.Combine(_directory, "InvalidBoot")).FullName;
        File.WriteAllText(Path.Combine(candidate, "first.json"), "{\"flow\":[null]}");
        var project = _viewModel.Workspace.SelectedProject;

        RunOnDispatcher(async () =>
        {
            Assert.False(await _viewModel.Workspace.ChangeConfigurationPathAsync(
                WorkspaceViewModel.ConfigurationPathKind.BootConfigDirectory, candidate));
            Assert.Same(project, _viewModel.Workspace.SelectedProject);
            Assert.Equal(_paths.BootConfigDirectory, _viewModel.Workspace.FlowConfigDirectory);
            Assert.Equal(DiagnosticStatusKind.Error, _viewModel.Workspace.StatusKind);
        });
    }

    [Fact]
    public void DataDirectorySwitch_WhenEntryCannotBeSaved_RestoresTargetSettings()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        Directory.CreateDirectory(_paths.ApplicationDataLocationFilePath);
        var dataDirectory = Directory.CreateDirectory(Path.Combine(_directory, "SelectedData")).FullName;
        var settingsFile = Path.Combine(dataDirectory, "settings.json");
        const string previousSettings = "{\"LogFileEnabled\":false}";
        File.WriteAllText(settingsFile, previousSettings);
        var project = _viewModel.Workspace.SelectedProject;

        RunOnDispatcher(async () =>
        {
            Assert.False(await _viewModel.Workspace.ChangeConfigurationPathAsync(
                WorkspaceViewModel.ConfigurationPathKind.ApplicationDataDirectory, dataDirectory));
            Assert.Equal(_directory, _viewModel.Workspace.ApplicationDataDirectory);
            Assert.Same(project, _viewModel.Workspace.SelectedProject);
            Assert.Equal(previousSettings, File.ReadAllText(settingsFile));
        });
    }

    [Fact]
    public void StandardUser_SeesFlashAndReadOnlyFlowForEachProject()
    {
        Assert.Equal("普通用户", _viewModel.Workspace.SelectedUserRole);
        Assert.Equal(2, _viewModel.ProjectNavigationItems.Count);
        Assert.All(_viewModel.ProjectNavigationItems, group =>
        {
            Assert.Equal(new[] { "固件刷写", "刷写流程" }, group.Pages.Select(page => page.Title));
            Assert.All(group.Pages, page => Assert.True(page.CanNavigate));
        });
        var selectedGroup = Assert.Single(_viewModel.ProjectNavigationItems,
            group => ReferenceEquals(group.Project, _viewModel.Workspace.SelectedProject));
        Assert.Equal(new[] { 0, 7 }, selectedGroup.Pages
            .Where(page => page.IsVisible)
            .Select(page => page.PageIndex));
        Assert.All(_viewModel.ProjectNavigationItems.Where(group => !ReferenceEquals(group.Project, _viewModel.Workspace.SelectedProject)),
            group => Assert.DoesNotContain(group.Pages, page => page.IsVisible));
        var secondGroup = _viewModel.ProjectNavigationItems[1];
        secondGroup.OpenCommand.Execute(null);
        Assert.Same(secondGroup.Project, _viewModel.Workspace.SelectedProject);
        Assert.Equal(0, _viewModel.SelectedShellIndex);

        secondGroup.Pages[1].NavigateCommand.Execute(null);
        Assert.Equal(7, _viewModel.SelectedShellIndex);
        Assert.Same(secondGroup.Pages[1],
            Assert.Single(_viewModel.ProjectNavigationItems.SelectMany(group => group.Pages), page => page.IsSelected));
        Assert.Equal(6, _viewModel.UdsNavigationItems.Count);
        Assert.Equal(2, _viewModel.VisibleToolCount);
        Assert.DoesNotContain(_viewModel.UdsNavigationItems, page => page.PageIndex == 0);
        Assert.Equal(new[] { 2, 6 }, _viewModel.UdsNavigationItems
            .Where(page => page.IsVisible)
            .Select(page => page.PageIndex));
        Assert.False(_viewModel.ProjectConfig.NewProjectCommand.CanExecute(null));
        Assert.False(_viewModel.FlowConfig.NewFlowCommand.CanExecute(null));
        Assert.False(_viewModel.FlowConfig.SaveFlowCommand.CanExecute(null));
        Assert.False(_viewModel.DeveloperOptions.SendManualFrameCommand.CanExecute(null));
    }

    [Fact]
    public void ProjectExpansion_IsIndependentOfTheCurrentPage()
    {
        var first = _viewModel.ProjectNavigationItems[0];
        var second = _viewModel.ProjectNavigationItems[1];
        Assert.True(first.IsExpanded);
        Assert.False(second.IsExpanded);

        second.IsExpanded = true;
        first.IsExpanded = false;
        Assert.Same(first.Project, _viewModel.Workspace.SelectedProject);
        Assert.All(second.Pages, page => Assert.True(page.IsVisible));
        Assert.All(first.Pages, page => Assert.False(page.IsVisible));

        Assert.True(_viewModel.NavigateToUdsPage(2));
        Assert.False(first.IsExpanded);
        Assert.True(second.IsExpanded);

        second.IsExpanded = false;
        second.OpenCommand.Execute(null);
        Assert.True(second.IsExpanded);
        Assert.Same(second.Project, _viewModel.Workspace.SelectedProject);
        Assert.Equal(0, _viewModel.SelectedShellIndex);
    }

    [Fact]
    public void ProjectFilter_FollowsProjectChangesWithoutChangingSelection()
    {
        var selected = _viewModel.Workspace.SelectedProject;
        _viewModel.ProjectNavigationFilter = "  ecu-7  ";
        Assert.True(_viewModel.ProjectNavigationView.IsEmpty);

        var project = new ProjectConfigEntry { ProjectName = "ECU-7107" };
        _viewModel.Workspace.Projects.Add(project);
        Assert.Same(project, Assert.Single(_viewModel.ProjectNavigationView.Cast<ProjectNavigationGroupViewModel>()).Project);
        Assert.Same(selected, _viewModel.Workspace.SelectedProject);

        _viewModel.Workspace.Projects.Remove(project);
        Assert.True(_viewModel.ProjectNavigationView.IsEmpty);

        _viewModel.ProjectNavigationFilter = string.Empty;
        Assert.Equal(_viewModel.ProjectNavigationItems, _viewModel.ProjectNavigationView.Cast<ProjectNavigationGroupViewModel>());
        Assert.Same(selected, _viewModel.Workspace.SelectedProject);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void StandardUser_CannotNavigateToAdministratorPages(int index)
    {
        Assert.False(_viewModel.NavigateToUdsPage(index));
        Assert.True(_viewModel.Workspace.IsProjectWorkspace);
        Assert.Equal(0, _viewModel.SelectedShellIndex);
        if (index is 1 or 3 or 4 or 5)
        {
            _viewModel.SelectedShellIndex = index;
            Assert.Equal(0, _viewModel.SelectedShellIndex);
        }
        _viewModel.ProjectConfig.NewProjectCommand.Execute(null);
        Assert.False(_viewModel.ProjectConfig.IsProjectEditorVisible);
    }

    [Fact]
    public void ProjectFlow_ShowsSavedStepsAndDisablesEditingInProjectWorkspace()
    {
        var bootRepository = new JsonBootConfigRepository(_paths);
        var sessionStep = BuiltInFlowStepTemplateCatalog.FindById("session.extended")!.CreateStep(1);
        var downloadStep = BuiltInFlowStepTemplateCatalog.FindById("download.application")!.CreateStep(2);
        var customStep = new FlashStepConfig { Id = 3, Name = "读取软件版本", Service = "0x22" };
        bootRepository.Save("first.json", new BootConfig { Flow = [customStep, downloadStep, sessionStep] });
        _viewModel.Workspace.RefreshProjectsCommand.Execute(null);
        _viewModel.Workspace.SelectedUserRole = "系统管理员";

        var project = _viewModel.Workspace.Projects[0];
        Assert.False(_viewModel.NavigateToProjectPage(project, 3));
        Assert.False(_viewModel.NavigateToProjectPage(project, 4));
        Assert.True(_viewModel.NavigateToProjectPage(project, 7));
        Assert.False(_viewModel.NavigateToUdsPage(7));
        Assert.Equal(7, _viewModel.SelectedShellIndex);
        Assert.Empty(_viewModel.ProjectFirmwareFlash.Session.ProjectFlowNotice);
        Assert.Equal(
            new[]
            {
                (1, "0x22", "—", "读取软件版本", "—"),
                (2, "下载流程", "—", "应用下载", "应用固件"),
                (3, "会话控制（0x10）", "0x03", "进入扩展诊断会话", "—")
            },
            _viewModel.ProjectFirmwareFlash.Session.ProjectFlowSteps.Select(step =>
                (step.Sequence, step.ServiceName, step.SubService, step.Description, step.FirmwareText)));

        var flowConfig = _viewModel.FlowConfig;
        Assert.False(_viewModel.FlowConfig.SaveFlowCommand.CanExecute(null));
        Assert.False(flowConfig.AddFlowStepCommand.CanExecute(null));
        Assert.False(flowConfig.DeleteFlowStepCommand.CanExecute(null));
        Assert.False(flowConfig.MoveFlowStepDownCommand.CanExecute(null));
        flowConfig.MoveFlowStepToIndex(flowConfig.FlowRows[0], 1);
        Assert.Equal(sessionStep.Name, flowConfig.FlowRows[0].Name);

        var secondProject = _viewModel.Workspace.Projects[1];
        Assert.True(_viewModel.NavigateToProjectPage(secondProject, 7));
        Assert.Empty(_viewModel.ProjectFirmwareFlash.Session.ProjectFlowSteps);
        Assert.Contains("没有流程节点", _viewModel.ProjectFirmwareFlash.Session.ProjectFlowNotice);
        Assert.True(_viewModel.NavigateToProjectPage(project, 7));
        File.Delete(Path.Combine(_paths.BootConfigDirectory, "first.json"));
        _viewModel.Workspace.RefreshProjectsCommand.Execute(null);
        Assert.Equal(project.ProjectName, _viewModel.Workspace.SelectedProject?.ProjectName);
        Assert.Empty(_viewModel.ProjectFirmwareFlash.Session.ProjectFlowSteps);
        Assert.Contains("找不到", _viewModel.ProjectFirmwareFlash.Session.ProjectFlowNotice);
    }

    [Fact]
    public void Administrator_OpensAllProjectConfigurationsInUdsWorkspace()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        var second = _viewModel.Workspace.Projects[1];
        _viewModel.Workspace.SelectedProject = second;
        Assert.True(_viewModel.NavigateToUdsPage(3));
        _viewModel.ProjectConfig.EditProjectCommand.Execute(null);
        Assert.False(_viewModel.Workspace.IsProjectWorkspace);
        Assert.Same(second, _viewModel.Workspace.SelectedProject);
        Assert.Equal("second.json", _viewModel.Workspace.SelectedBootConfig);
        Assert.Equal("second.bin", _viewModel.ProjectFirmwareFlash.Session.DriverFilePath);
        Assert.True(_viewModel.ProjectConfig.IsProjectEditorVisible);
        Assert.Equal(second.ProjectName, _viewModel.ProjectConfig.ProjectEditor.ProjectName);
        Assert.True(_viewModel.ProjectConfig.SaveProjectEditorCommand.CanExecute(null));
        Assert.True(_viewModel.ProjectConfig.DeleteProjectEditorCommand.CanExecute(null));
        Assert.Empty(_viewModel.ProjectNavigationItems.SelectMany(group => group.Pages).Where(page => page.IsSelected));
        var selectedPage = Assert.Single(_viewModel.UdsNavigationItems.Where(page => page.IsSelected));
        Assert.Equal("项目配置", selectedPage.Title);
        Assert.Equal(3, selectedPage.PageIndex);
    }

    [Fact]
    public void UdsWorkspace_FollowsSelectedProjectForFlashConfiguration()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        var first = _viewModel.Workspace.SelectedProject;
        Assert.Equal("项目一", first!.ProjectName);
        Assert.True(_viewModel.NavigateToUdsPage(1));
        Assert.Equal(6, _viewModel.UdsNavigationItems.Count(page => page.IsVisible));
        Assert.Equal(6, _viewModel.VisibleToolCount);
        Assert.False(_viewModel.NavigateToUdsPage(0));

        _viewModel.Workspace.SelectedProject = _viewModel.Workspace.Projects[1];
        Assert.True(_viewModel.Workspace.IsUdsWorkspace);
        Assert.Equal("second.json", _viewModel.Workspace.SelectedBootConfig);
        Assert.Equal("second.bin", _viewModel.ProjectFirmwareFlash.Session.DriverFilePath);

        Assert.True(_viewModel.NavigateToProjectPage(_viewModel.Workspace.Projects[0], 0));
        Assert.Equal("first.json", _viewModel.Workspace.SelectedBootConfig);
        Assert.Equal("first.bin", _viewModel.ProjectFirmwareFlash.Session.DriverFilePath);
        Assert.Equal(2, _viewModel.Workspace.Projects.Count);
    }

    [Fact]
    public void RoleDowngrade_ReturnsToProjectContextAndKeepsSettingsAccessible()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        Assert.True(_viewModel.NavigateToUdsPage(1));
        _viewModel.Workspace.SelectedUserRole = "普通用户";
        Assert.True(_viewModel.Workspace.IsProjectWorkspace);
        Assert.Equal(6, _viewModel.SelectedShellIndex);
        Assert.Equal(6, Assert.Single(_viewModel.UdsNavigationItems.Where(page => page.IsSelected)).PageIndex);
        Assert.False(_viewModel.NavigateToUdsPage(1));
        Assert.False(_viewModel.FlowConfig.NewFlowCommand.CanExecute(null));
        Assert.True(_viewModel.NavigateToUdsPage(6));
    }

    [Fact]
    public void BusyWorkspace_BlocksProjectModeRoleAndRefreshChanges()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        var project = _viewModel.Workspace.SelectedProject;
        _viewModel.Workspace.IsBusy = true;
        Assert.False(_viewModel.NavigateToProjectPage(_viewModel.Workspace.Projects[1], 0));
        Assert.False(_viewModel.NavigateToUdsPage(1));
        _viewModel.Workspace.SelectedUserRole = "普通用户";
        _viewModel.Workspace.SelectedProject = _viewModel.Workspace.Projects[1];
        Assert.Equal("系统管理员", _viewModel.Workspace.SelectedUserRole);
        Assert.Same(project, _viewModel.Workspace.SelectedProject);
        Assert.False(_viewModel.Workspace.RefreshProjectsCommand.CanExecute(null));
        Assert.False(_viewModel.ProjectConfig.NewProjectCommand.CanExecute(null));
        _viewModel.Workspace.IsBusy = false;
        Assert.True(_viewModel.NavigateToUdsPage(1));
    }

    [Fact]
    public void SharedLog_ShowsAndClearsAllProjectRecords()
    {
        _viewModel.SystemLog.LogEntries.Clear();
        _viewModel.SystemLog.LogEntries.Add(new(DateTime.Now, DiagnosticStatusKind.Neutral, "项目一的记录") { ProjectName = "项目一" });
        _viewModel.SystemLog.LogEntries.Add(new(DateTime.Now, DiagnosticStatusKind.Error, "项目二的记录") { ProjectName = "项目二" });
        _viewModel.SystemLog.LogEntries.Add(new(DateTime.Now, DiagnosticStatusKind.Neutral, "全局记录"));
        Assert.False(_viewModel.NavigateToProjectPage(_viewModel.Workspace.Projects[1], 2));
        Assert.True(_viewModel.NavigateToUdsPage(2));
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
    public async Task Role_SurvivesRestartAndRestoresFirstProject()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        _viewModel.Workspace.SelectedProject = _viewModel.Workspace.Projects[1];
        var settings = JsonDocument.Parse(File.ReadAllText(_paths.SettingsFilePath));
        Assert.Equal("系统管理员", settings.RootElement.GetProperty("UserRole").GetString());
        Assert.False(settings.RootElement.TryGetProperty("UdsConfiguration", out _));
        Assert.False(settings.RootElement.TryGetProperty("UdsConfigurationSource", out _));

        var restarted = CreateViewModel();
        RunOnDispatcher(() => restarted.InitializeAsync());
        Assert.True(restarted.Workspace.IsSystemAdministrator);
        Assert.Equal("项目一", restarted.Workspace.SelectedProject!.ProjectName);
        Assert.Equal("first.json", restarted.Workspace.SelectedBootConfig);
        Assert.Equal("first.bin", restarted.ProjectFirmwareFlash.Session.DriverFilePath);
        await restarted.DisposeAsync();
    }

    [Fact]
    public void ProjectSave_OnlyChangesCurrentProjectAndPreservesItsLogs()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        _viewModel.Workspace.SelectedProject = _viewModel.Workspace.Projects[1];
        var seedKeyDll = new ProjectSeedKeyDllConfig { DllPath = "SeedKey/second.dll", Variant = "variant-b" };
        _viewModel.Workspace.SelectedProject.SeedKeyDll = seedKeyDll;
        var originalLog = new SystemLogEntry(DateTime.Now, DiagnosticStatusKind.Neutral, "项目二的历史记录") { ProjectName = "项目二" };
        _viewModel.SystemLog.LogEntries.Add(originalLog);
        _viewModel.NavigateToUdsPage(3);
        _viewModel.ProjectConfig.EditProjectCommand.Execute(null);
        _viewModel.ProjectConfig.ProjectEditor.ProjectName = "项目二已更新";
        _viewModel.ProjectConfig.SaveProjectEditorCommand.Execute(null);

        var saved = new JsonProjectConfigRepository(_paths).LoadAll();
        Assert.Equal("项目一", saved[0].ProjectName);
        Assert.Equal("项目二已更新", saved[1].ProjectName);
        Assert.Null(saved[0].SeedKeyDll);
        Assert.Equal(seedKeyDll, saved[1].SeedKeyDll);
        Assert.False(_viewModel.ProjectConfig.IsProjectEditorVisible);
        Assert.DoesNotContain(_viewModel.SystemLog.LogEntries, entry => entry.ProjectName == "项目二");
        Assert.Equal("项目二已更新", _viewModel.Workspace.SelectedProject!.ProjectName);
        Assert.True(_viewModel.NavigateToProjectPage(_viewModel.Workspace.SelectedProject, 0));
        Assert.Contains(originalLog with { ProjectName = "项目二已更新" }, _viewModel.SystemLog.WorkspaceLogEntries);
        Assert.DoesNotContain(_viewModel.SystemLog.WorkspaceLogEntries, entry => entry.ProjectName == "项目一");
    }

    [Fact]
    public void NoProjects_LeavesFlashUnavailableInUdsWorkspace()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        new JsonProjectConfigRepository(_paths).SaveAll([]);
        _viewModel.Workspace.RefreshProjectsCommand.Execute(null);
        Assert.Empty(_viewModel.Workspace.Projects);
        Assert.False(_viewModel.NavigateToUdsPage(0));
        Assert.True(_viewModel.NavigateToUdsPage(1));
        Assert.Null(_viewModel.Workspace.SelectedProject);
        Assert.Equal("请先选择项目", _viewModel.Workspace.FlashCommunicationSummaryText);
        Assert.False(_viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void UdsProjectSelection_LinksBootFirmwareProtocolAndBaudRate(int pageIndex)
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        var second = _viewModel.Workspace.Projects[1];
        second.PhysicalRequestId = "0x700";
        second.FunctionalRequestId = "0x7DF";
        second.ResponseAddressId = "0x708";
        second.CanProtocol = "CANFD";
        second.BaudRate = "250K";
        second.FlashFilePath = "second-app.bin";
        _viewModel.Workspace.SelectedBaudRateMode = "跟随项目";

        Assert.True(_viewModel.NavigateToUdsPage(pageIndex));
        _viewModel.Workspace.SelectedProject = second;

        Assert.True(_viewModel.Workspace.IsUdsWorkspace);
        Assert.Equal(pageIndex, _viewModel.SelectedShellIndex);
        Assert.Equal("second.json", _viewModel.Workspace.SelectedBootConfig);
        Assert.Equal("second.bin", _viewModel.ProjectFirmwareFlash.Session.DriverFilePath);
        Assert.Equal("second-app.bin", _viewModel.ProjectFirmwareFlash.Session.ApplicationFilePath);
        Assert.Equal("250K", _viewModel.Workspace.SelectedBaudRate);
        Assert.True(_viewModel.Workspace.IsCanFdRequested);
        Assert.Contains("0x700", _viewModel.Workspace.FlashCommunicationSummaryText);
        Assert.Contains("0x708", _viewModel.Workspace.FlashCommunicationSummaryText);
        Assert.Contains(second.ProjectName, _viewModel.StatusBarProjectText);
        Assert.All(_viewModel.ProjectNavigationItems.SelectMany(group => group.Pages), page => Assert.False(page.IsSelected));
        Assert.Equal(pageIndex, Assert.Single(_viewModel.UdsNavigationItems.Where(page => page.IsSelected)).PageIndex);
    }

    [Fact]
    public void BusyUdsWorkspace_BlocksConfigurationChangesAndKeepsFrameToolsAvailable()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        _viewModel.NavigateToUdsPage(1);
        var project = _viewModel.Workspace.SelectedProject;
        _viewModel.Workspace.IsBusy = true;
        _viewModel.Workspace.SelectedProject = _viewModel.Workspace.Projects[1];

        Assert.Same(project, _viewModel.Workspace.SelectedProject);
        Assert.Equal("first.json", _viewModel.Workspace.SelectedBootConfig);
        Assert.True(_viewModel.DeveloperOptions.ToggleFrameCaptureCommand.CanExecute(null));
        Assert.True(_viewModel.DeveloperOptions.ToggleFrameFilterCommand.CanExecute(null));
        Assert.True(_viewModel.DeveloperOptions.ExportFramesCommand.CanExecute(null));
        Assert.True(_viewModel.DeveloperOptions.ClearFramesCommand.CanExecute(null));
        _viewModel.Workspace.IsBusy = false;
    }

    [Fact]
    public void FlowStepEditor_NotifiesCommandAvailabilityWhenBusyStateAndRowsChange()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        Assert.True(_viewModel.NavigateToUdsPage(4));
        var flowConfig = _viewModel.FlowConfig;
        var addCommand = flowConfig.AddFlowStepCommand;
        var confirmCommand = flowConfig.ConfirmAddFlowStepCommand;
        var saveCommand = _viewModel.FlowConfig.SaveFlowCommand;
        var canAdd = addCommand.CanExecute(null);
        var canConfirm = confirmCommand.CanExecute(null);
        var canSave = saveCommand.CanExecute(null);
        addCommand.CanExecuteChanged += (_, _) => canAdd = addCommand.CanExecute(null);
        confirmCommand.CanExecuteChanged += (_, _) => canConfirm = confirmCommand.CanExecute(null);
        saveCommand.CanExecuteChanged += (_, _) => canSave = saveCommand.CanExecute(null);

        Assert.True(canAdd);
        Assert.False(canSave);
        addCommand.Execute(null);
        flowConfig.SelectedFlowStepTemplate = flowConfig.FlowStepTemplates.First(template => template.Id == "session.extended");
        Assert.True(canConfirm);

        _viewModel.Workspace.IsBusy = true;
        Assert.False(canAdd);
        Assert.False(canConfirm);
        _viewModel.Workspace.IsBusy = false;
        Assert.True(canAdd);
        Assert.True(canConfirm);

        confirmCommand.Execute(null);
        Assert.True(canSave);
        Assert.Same(Assert.Single(flowConfig.FlowRows), flowConfig.SelectedFlowStep);
        flowConfig.DeleteFlowStepCommand.Execute(null);
        Assert.Empty(flowConfig.FlowRows);
        Assert.False(canSave);
    }

    [Fact]
    public void NewProjectFlow_InUdsWorkspaceCreatesAndSavesProjectDraft()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        _viewModel.NavigateToUdsPage(4);
        _viewModel.FlowConfig.NewFlowCommand.Execute(null);
        _viewModel.FlowConfig.NewFlowProjectName = "新增项目流程";
        _viewModel.FlowConfig.CreateFlowProjectFromTemplate = false;
        _viewModel.FlowConfig.ConfirmNewFlowProjectCommand.Execute(null);

        Assert.Equal(3, _viewModel.Workspace.Projects.Count);
        Assert.Equal("新增项目流程", _viewModel.Workspace.SelectedProject!.ProjectName);
        Assert.Equal("新增项目流程.json", _viewModel.Workspace.SelectedBootConfig);
        Assert.False(File.Exists(Path.Combine(_paths.BootConfigDirectory, "新增项目流程.json")));
        var flowConfig = _viewModel.FlowConfig;
        flowConfig.AddFlowStepCommand.Execute(null);
        flowConfig.SelectedFlowStepTemplate = flowConfig.FlowStepTemplates.First(template => template.Id == "session.extended");
        flowConfig.ConfirmAddFlowStepCommand.Execute(null);
        _viewModel.FlowConfig.SaveFlowCommand.Execute(null);

        Assert.True(File.Exists(Path.Combine(_paths.BootConfigDirectory, "新增项目流程.json")));
        Assert.Contains(new JsonProjectConfigRepository(_paths).LoadAll(), project => project.ProjectName == "新增项目流程");
        Assert.Single(flowConfig.FlowRows);
    }

    [Fact]
    public void NewProjectFlow_FromTemplate_SavesLoadedFieldsAndEditedFlow()
    {
        var templatePath = Path.Combine(_paths.BootConfigDirectory, "standalone.json");
        var targetPath = Path.Combine(_paths.BootConfigDirectory, "模板项目.json");
        var template = JsonNode.Parse(File.ReadAllText(templatePath))!;
        var sessionStep = BuiltInFlowStepTemplateCatalog.FindById("session.extended")!.CreateStep(1);
        template["flow"] = JsonSerializer.SerializeToNode(new[] { sessionStep });
        template["vendorData"] = JsonValue.Create("产品设置");
        File.WriteAllText(templatePath, template.ToJsonString());

        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        _viewModel.NavigateToUdsPage(4);
        _viewModel.FlowConfig.NewFlowCommand.Execute(null);
        _viewModel.FlowConfig.NewFlowProjectName = "模板项目";
        _viewModel.FlowConfig.CreateFlowProjectFromTemplate = true;
        _viewModel.FlowConfig.SelectedFlowProjectTemplate = "standalone.json";
        _viewModel.FlowConfig.ConfirmNewFlowProjectCommand.Execute(null);

        Assert.False(File.Exists(targetPath));
        File.Delete(templatePath);
        Assert.Single(_viewModel.FlowConfig.FlowRows).TesterPresentIntervalMs = "1500";
        _viewModel.FlowConfig.SaveFlowCommand.Execute(null);

        Assert.Equal(DiagnosticStatusKind.Success, _viewModel.Workspace.StatusKind);
        using var saved = JsonDocument.Parse(File.ReadAllText(targetPath));
        var root = saved.RootElement;
        Assert.Equal("模板项目", root.GetProperty("name").GetString());
        Assert.Equal("产品设置", root.GetProperty("vendorData").GetString());
        Assert.Equal("1500", root.GetProperty("flow")[0].GetProperty("testerPresentIntervalMs").GetString());
    }

    [Fact]
    public async Task UdsProjectFlash_UsesProjectAddressesAndFirmwareWithMock()
    {
        var sessionStep = BuiltInFlowStepTemplateCatalog.FindById("session.extended")!.CreateStep(1);
        var downloadStep = BuiltInFlowStepTemplateCatalog.FindById("download.application")!.CreateStep(2);
        downloadStep.CrcAlgorithm = "CRC32";
        var crcStep = BuiltInFlowStepTemplateCatalog.FindById("routine.crc.application")!.CreateStep(3);
        crcStep.Extend = ["0x02", "0x02", "${application.crc:u32be}"];
        new JsonBootConfigRepository(_paths).Save("project-mock.json", new BootConfig { Flow = [sessionStep, downloadStep, crcStep] });
        var applicationPath = Path.Combine(_directory, "project-app.bin");
        await File.WriteAllBytesAsync(applicationPath, Enumerable.Range(0, 64).Select(value => (byte)value).ToArray());
        var project = _viewModel.Workspace.Projects[1];
        project.BootConfigFile = "project-mock.json";
        project.DriveFilePath = string.Empty;
        project.FlashFilePath = applicationPath;
        project.PhysicalRequestId = "0x710";
        project.FunctionalRequestId = "0x7DF";
        project.ResponseAddressId = "0x718";
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        _viewModel.NavigateToUdsPage(1);
        _viewModel.Workspace.SelectedProject = project;
        _viewModel.Workspace.SelectedDeviceType = "Mock";
        _viewModel.ProjectFirmwareFlash.Session.ConnectCommand.Execute(null);
        await WaitUntilAsync(() => !_viewModel.ProjectFirmwareFlash.Session.ConnectCommand.IsRunning);
        Assert.True(_viewModel.Workspace.IsConnected, _viewModel.Workspace.StatusText);
        Assert.Null(_viewModel.ProjectFirmwareFlash.Session.ProjectFlashConfigurationError);
        await WaitUntilAsync(() => _viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.CanExecute(null));
        Assert.Equal("已就绪", _viewModel.ProjectFirmwareFlash.Session.ProjectFlashQueueStatusText);
        Assert.Empty(_viewModel.SystemLog.ProjectFlashLogEntries);

        string? packagesWhenCrcStarts = null;
        _viewModel.ProjectFirmwareFlash.Session.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(FlashSessionViewModel.ProjectFlashStages)
                && _viewModel.ProjectFirmwareFlash.Session.ProjectFlashStages.Any(stage => stage.ServiceText == "0x31 (0202)"
                    && stage.StatusKind == DiagnosticStatusKind.Running))
            {
                packagesWhenCrcStarts = _viewModel.ProjectFirmwareFlash.Session.ProjectFlashPackageProgressText;
            }
        };
        _viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.Execute(null);
        await WaitUntilAsync(() => !_viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.IsRunning);

        Assert.Equal(DiagnosticStatusKind.Success, _viewModel.ProjectFirmwareFlash.Session.DownloadStatusKind);
        Assert.Equal(100, _viewModel.ProjectFirmwareFlash.Session.Progress);
        Assert.Equal("0 / 1", packagesWhenCrcStarts);
        Assert.Equal("1 / 1", _viewModel.ProjectFirmwareFlash.Session.ProjectFlashPackageProgressText);
        Assert.Equal("未配置", _viewModel.ProjectFirmwareFlash.Session.ProjectFlashStages.Single(stage => stage.Title == "擦除目标内存").StatusText);
        Assert.Equal(DiagnosticStatusKind.Success,
            _viewModel.ProjectFirmwareFlash.Session.ProjectFlashStages.Single(stage => stage.ServiceText == "0x31 (0202)").StatusKind);
        Assert.True(_viewModel.NavigateToProjectPage(project, 7));
        Assert.Same(_viewModel.ProjectFirmwareFlash.Session.ProjectFlowSteps[^1], _viewModel.ProjectFlashFlow.SelectedProjectFlowStep);
        Assert.All(_viewModel.ProjectFirmwareFlash.Session.ProjectFlowSteps, step => Assert.Equal(DiagnosticStatusKind.Success, step.StatusKind));
        Assert.Equal(applicationPath, Assert.Single(_viewModel.ProjectFirmwareFlash.Session.ProjectFirmwareFiles).FilePath);
        Assert.Contains(_viewModel.DeveloperOptions.Frames, frame => frame.IdText == "0x00000710");
        Assert.Contains(_viewModel.DeveloperOptions.Frames, frame => frame.IdText == "0x00000718");
        var diagnostics = _viewModel.DeveloperOptions.Session.FlashDiagnostics;
        Assert.Equal(3, diagnostics.Nodes.Count);
        Assert.All(diagnostics.Nodes, node => Assert.Equal(DiagnosticStatusKind.Success, node.StatusKind));
        Assert.EndsWith(sessionStep.Name, diagnostics.Nodes[0].DisplayName);
        Assert.EndsWith(crcStep.Name, diagnostics.Nodes[2].DisplayName);
        var allCommunications = diagnostics.Communications;
        diagnostics.SelectedNode = diagnostics.Nodes[0];
        Assert.Collection(diagnostics.Communications,
            request => Assert.Equal(("TX", "10 03"), (request.Direction, request.FullDataText)),
            response => Assert.Equal(("RX", "50 03 00 32 01 F4"), (response.Direction, response.FullDataText)));
        diagnostics.SelectedNode = diagnostics.Nodes[1];
        var transfer = Assert.Single(diagnostics.Communications, message => message.FullDataText.StartsWith("36 01 "));
        Assert.StartsWith("块 0x01 · 66 字节", transfer.DataPreview);
        Assert.EndsWith("3C 3D 3E 3F", transfer.FullDataText);
        diagnostics.ShowAllCommunicationsCommand.Execute(null);
        Assert.Same(allCommunications, diagnostics.Communications);
        Assert.Contains(_viewModel.SystemLog.ProjectFlashLogEntries,
            entry => entry.Message.StartsWith('[') && entry.DisplayMessage == "刷写完成。");
        Assert.DoesNotContain(_viewModel.SystemLog.ProjectFlashLogEntries, entry => entry.Message.Contains("CAN 已连接"));
        Assert.Contains(_viewModel.SystemLog.LogEntries, entry => entry.Message.Contains("刷写完成") && entry.ProjectName == project.ProjectName);
    }

    [Fact]
    public async Task ProjectFlash_RejectsInvalidFirmwareAndChangesToThePreviewedFlow()
    {
        var repository = new JsonBootConfigRepository(_paths);
        var downloadStep = BuiltInFlowStepTemplateCatalog.FindById("download.application")!.CreateStep(1);
        repository.Save("first.json", new BootConfig { Flow = [downloadStep] });
        _viewModel.Workspace.RefreshProjectsCommand.Execute(null);
        _viewModel.Workspace.SelectedDeviceType = "Mock";
        _viewModel.ProjectFirmwareFlash.Session.ConnectCommand.Execute(null);
        await WaitUntilAsync(() => !_viewModel.ProjectFirmwareFlash.Session.ConnectCommand.IsRunning);
        Assert.True(_viewModel.Workspace.IsConnected);

        Assert.Equal(DiagnosticStatusKind.Warning, Assert.Single(_viewModel.ProjectFirmwareFlash.Session.ProjectFirmwareFiles).StatusKind);
        Assert.False(_viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.CanExecute(null));

        var path = Path.Combine(_directory, "application.bin");
        await File.WriteAllBytesAsync(path, []);
        _viewModel.ProjectFirmwareFlash.Session.ApplicationFilePath = path;
        await WaitUntilAsync(() => Assert.Single(_viewModel.ProjectFirmwareFlash.Session.ProjectFirmwareFiles).StatusKind == DiagnosticStatusKind.Error);
        Assert.False(_viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.CanExecute(null));

        await File.WriteAllBytesAsync(path, [1, 2, 3, 4]);
        _viewModel.ProjectFirmwareFlash.Session.ApplicationFilePath = path;
        await WaitUntilAsync(() => _viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.CanExecute(null));

        File.Delete(path);
        _viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.Execute(null);
        await WaitUntilAsync(() => !_viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.IsRunning);
        Assert.Equal(DiagnosticStatusKind.Error, Assert.Single(_viewModel.ProjectFirmwareFlash.Session.ProjectFirmwareFiles).StatusKind);
        Assert.Contains("文件不存在", _viewModel.ProjectFirmwareFlash.Session.ProjectFlashDetailText);
        Assert.Contains(_viewModel.SystemLog.ProjectFlashLogEntries, entry => entry.Message.Contains("文件不存在"));
        Assert.Equal("0 / 1", _viewModel.ProjectFirmwareFlash.Session.ProjectFlashPackageProgressText);
        Assert.Empty(_viewModel.DeveloperOptions.Frames);

        await File.WriteAllBytesAsync(path, [1, 2, 3, 4]);
        _viewModel.ProjectFirmwareFlash.Session.ApplicationFilePath = path;
        await WaitUntilAsync(() => _viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.CanExecute(null));
        var addedStep = BuiltInFlowStepTemplateCatalog.FindById("reset.hard")!.CreateStep(2);
        repository.Save("first.json", new BootConfig { Flow = [downloadStep, addedStep] });

        _viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.Execute(null);
        await WaitUntilAsync(() => !_viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.IsRunning);

        Assert.Equal(DiagnosticStatusKind.Error, _viewModel.ProjectFirmwareFlash.Session.DownloadStatusKind);
        Assert.Contains("BOOT 流程文件已更新", _viewModel.ProjectFirmwareFlash.Session.ProjectFlashDetailText);
        Assert.Empty(_viewModel.DeveloperOptions.Frames);
        Assert.False(Assert.Single(_viewModel.ProjectFirmwareFlash.Session.ProjectFlowSteps).IsExecuting);
    }

    [Fact]
    public async Task ProjectFlash_ChecksTheSelectedProjectsSeedKeyDllBeforeSendingRequests()
    {
        var projectDirectory = Path.Combine(_directory, "project configuration");
        var projectPath = Path.Combine(projectDirectory, "projects.json");
        var firstDll = Path.Combine(projectDirectory, "SeedKey", "first.dll");
        var secondDll = Path.Combine(_directory, "second.dll");
        Directory.CreateDirectory(Path.GetDirectoryName(firstDll)!);
        // 只检查文件定位和刷写预检，测试不会执行 DLL。
        File.WriteAllBytes(firstDll, []);

        var seedStep = BuiltInFlowStepTemplateCatalog.FindById("security.level1.seed")!.CreateStep(1);
        var keyStep = BuiltInFlowStepTemplateCatalog.FindById("security.level1.key")!.CreateStep(2);
        keyStep.SecurityAlgorithm = "ECU_DLL";
        new JsonBootConfigRepository(_paths).Save("first.json", new BootConfig { Flow = [seedStep, keyStep] });
        new JsonProjectConfigRepository(new AppConfigurationPaths { ProjectConfigPathOverride = projectPath }).SaveAll(
        [
            new()
            {
                ProjectName = "项目一", BootConfigFile = "first.json",
                SeedKeyDll = new() { DllPath = "SeedKey/first.dll" }
            },
            new()
            {
                ProjectName = "项目二", BootConfigFile = "first.json",
                SeedKeyDll = new() { DllPath = secondDll }
            }
        ]);
        RunOnDispatcher(async () =>
        {
            _viewModel.Workspace.SelectedUserRole = "系统管理员";
            Assert.True(await _viewModel.Workspace.ChangeConfigurationPathAsync(
                WorkspaceViewModel.ConfigurationPathKind.ProjectConfigFile, projectPath));
        });

        _viewModel.Workspace.SelectedProject = _viewModel.Workspace.Projects[0];
        Assert.Null(_viewModel.ProjectFirmwareFlash.Session.ProjectFlashConfigurationError);
        _viewModel.Workspace.SelectedProject = _viewModel.Workspace.Projects[1];
        Assert.Contains(secondDll, _viewModel.ProjectFirmwareFlash.Session.ProjectFlashConfigurationError);
        _viewModel.Workspace.SelectedProject = _viewModel.Workspace.Projects[0];
        Assert.Null(_viewModel.ProjectFirmwareFlash.Session.ProjectFlashConfigurationError);

        _viewModel.Workspace.SelectedDeviceType = "Mock";
        _viewModel.ProjectFirmwareFlash.Session.ConnectCommand.Execute(null);
        await WaitUntilAsync(() => !_viewModel.ProjectFirmwareFlash.Session.ConnectCommand.IsRunning);
        Assert.True(_viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.CanExecute(null));

        File.Delete(firstDll);
        _viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.Execute(null);
        await WaitUntilAsync(() => !_viewModel.ProjectFirmwareFlash.Session.StartFlashCommand.IsRunning);

        Assert.Equal(DiagnosticStatusKind.Error, _viewModel.ProjectFirmwareFlash.Session.DownloadStatusKind);
        Assert.Contains(firstDll, _viewModel.ProjectFirmwareFlash.Session.ProjectFlashDetailText);
        Assert.Empty(_viewModel.DeveloperOptions.Frames);
    }

    [Fact]
    public void SavingUdsProjectFlow_PreservesSelectionScriptsAndUneditedFields()
    {
        new JsonBootConfigRepository(_paths).Save("first.json", new BootConfig
        {
            Flow = [BuiltInFlowStepTemplateCatalog.FindById("session.extended")!.CreateStep(1)],
            Scripts = [new() { Id = "keep-script", Code = "keep source" }]
        });
        var path = Path.Combine(_paths.BootConfigDirectory, "first.json");
        var original = JsonNode.Parse(File.ReadAllText(path))!;
        original["scripts"] = JsonSerializer.SerializeToNode(new[] { new FlowScriptConfig { Id = "keep-script", Code = "keep source" } });
        original["vendorData"] = JsonValue.Create("保留扩展数据");
        File.WriteAllText(path, original.ToJsonString());
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        _viewModel.NavigateToUdsPage(4);
        var selectedProject = _viewModel.Workspace.SelectedProject;
        _viewModel.FlowConfig.FlowRows[0].TesterPresentIntervalMs = "1500";
        var replaceCount = 0;
        _viewModel.Workspace.Projects.CollectionChanged += (_, args) =>
        {
            if (args.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Replace)
            {
                replaceCount++;
            }
        };

        _viewModel.FlowConfig.SaveFlowCommand.Execute(null);

        Assert.Equal(DiagnosticStatusKind.Success, _viewModel.Workspace.StatusKind);
        Assert.Equal(0, replaceCount);
        Assert.Same(selectedProject, _viewModel.Workspace.SelectedProject);
        Assert.Equal("first.json", _viewModel.Workspace.SelectedBootConfig);
        Assert.Equal("1500", Assert.Single(_viewModel.FlowConfig.FlowRows).TesterPresentIntervalMs);
        var saved = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.Equal("保留扩展数据", saved["vendorData"]!.GetValue<string>());
        Assert.Equal("keep source", saved["scripts"]![0]!["code"]!.GetValue<string>());
        Assert.Equal("1500", saved["flow"]![0]!["testerPresentIntervalMs"]!.GetValue<string>());
    }

    [Fact]
    public void LeavingFlowPage_CanCancelOrSaveBeforeSelectingAnotherPage()
    {
        new JsonBootConfigRepository(_paths).Save("first.json", new BootConfig
        {
            Flow = [BuiltInFlowStepTemplateCatalog.FindById("session.extended")!.CreateStep(1)]
        });
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        Assert.True(_viewModel.NavigateToUdsPage(4));
        var editor = _viewModel.FlowConfig;
        var row = Assert.Single(editor.FlowRows);
        row.TesterPresentIntervalMs = "1500";
        editor.ConfirmLeave = (_, _) => UnsavedChangesChoice.Cancel;

        var currentProject = _viewModel.Workspace.SelectedProject;
        Assert.False(_viewModel.NavigateToProjectPage(_viewModel.Workspace.Projects[1], 0));
        Assert.Same(currentProject, _viewModel.Workspace.SelectedProject);
        Assert.False(_viewModel.NavigateToUdsPage(6));
        Assert.Equal(4, _viewModel.SelectedShellIndex);
        Assert.Equal("1500", Assert.Single(editor.FlowRows).TesterPresentIntervalMs);

        editor.ConfirmLeave = (_, _) => UnsavedChangesChoice.Save;
        Assert.True(_viewModel.NavigateToUdsPage(6));
        Assert.Equal(6, _viewModel.SelectedShellIndex);
        var saved = new JsonBootConfigRepository(_paths).Load("first.json");
        Assert.Equal("1500", Assert.Single(saved.Flow).TesterPresentIntervalMs);
    }

    [Fact]
    public void LeavingFlowPage_CanDiscardNewProjectDraft()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        Assert.True(_viewModel.NavigateToUdsPage(4));
        var editor = _viewModel.FlowConfig;
        editor.NewFlowCommand.Execute(null);
        editor.NewFlowProjectName = "待放弃的配置";
        editor.CreateFlowProjectFromTemplate = false;
        editor.ConfirmNewFlowProjectCommand.Execute(null);
        Assert.Equal("待放弃的配置", _viewModel.Workspace.SelectedProject?.ProjectName);
        editor.ConfirmLeave = (_, _) => UnsavedChangesChoice.Discard;

        Assert.True(_viewModel.NavigateToUdsPage(6));
        Assert.Equal(2, _viewModel.Workspace.Projects.Count);
        Assert.Contains(_viewModel.Workspace.SelectedProject!, _viewModel.Workspace.Projects);
        Assert.False(File.Exists(Path.Combine(_paths.BootConfigDirectory, "待放弃的配置.json")));
    }

    [Fact]
    public void LeavingProjectEditor_CanCancelOrSaveAndOpenTheUpdatedProject()
    {
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        Assert.True(_viewModel.NavigateToUdsPage(3));
        var original = _viewModel.Workspace.SelectedProject;
        var editor = _viewModel.ProjectConfig;
        editor.EditProjectCommand.Execute(null);
        editor.ProjectEditor.ProjectName = "重命名项目";
        editor.ConfirmLeave = (_, _) => UnsavedChangesChoice.Cancel;

        Assert.False(_viewModel.NavigateToProjectPage(original, 0));
        Assert.True(editor.IsProjectEditorVisible);
        Assert.Equal(ShellPage.ProjectConfig, _viewModel.SelectedShellPage);

        editor.ConfirmLeave = (_, _) => UnsavedChangesChoice.Save;
        Assert.True(_viewModel.NavigateToProjectPage(original, 0));
        Assert.False(editor.IsProjectEditorVisible);
        Assert.Equal(ShellPage.ProjectFirmwareFlash, _viewModel.SelectedShellPage);
        Assert.Equal("重命名项目", _viewModel.Workspace.SelectedProject?.ProjectName);
        Assert.Contains(new JsonProjectConfigRepository(_paths).LoadAll(), project => project.ProjectName == "重命名项目");
    }

    [Fact]
    public void ClosingWithUnsavedFlow_CancelKeepsEditingAndSavePersists()
    {
        var repository = new JsonBootConfigRepository(_paths);
        repository.Save("first.json", new BootConfig
        {
            Flow = [BuiltInFlowStepTemplateCatalog.FindById("session.extended")!.CreateStep(1)]
        });
        _viewModel.Workspace.SelectedUserRole = "系统管理员";
        Assert.True(_viewModel.NavigateToUdsPage(4));
        var editor = _viewModel.FlowConfig;
        Assert.Single(editor.FlowRows).TesterPresentIntervalMs = "1500";
        editor.ConfirmLeave = (_, _) => UnsavedChangesChoice.Cancel;

        RunOnDispatcher(async () =>
        {
            Assert.False(await _viewModel.TryCloseAsync());
            Assert.False(_viewModel.Workspace.IsClosing);
            Assert.Equal("1500", Assert.Single(editor.FlowRows).TesterPresentIntervalMs);

            editor.ConfirmLeave = (_, _) => UnsavedChangesChoice.Save;
            Assert.True(await _viewModel.TryCloseAsync());
        });
        Assert.Equal("1500", Assert.Single(repository.Load("first.json").Flow).TesterPresentIntervalMs);
    }

    [Fact]
    public void SwitchingFromDiscardedDraft_PublishesTheDestinationTogether()
    {
        var workspace = _viewModel.Workspace;
        var destination = workspace.Projects[1];
        workspace.SelectedUserRole = "系统管理员";
        Assert.True(_viewModel.NavigateToUdsPage(4));
        var editor = _viewModel.FlowConfig;
        editor.NewFlowCommand.Execute(null);
        editor.NewFlowProjectName = "待移除草稿";
        editor.CreateFlowProjectFromTemplate = false;
        editor.ConfirmNewFlowProjectCommand.Execute(null);
        var draft = workspace.SelectedProject;
        editor.ConfirmLeave = (_, _) => UnsavedChangesChoice.Discard;

        List<(ShellPage Page, bool ProjectMode, ProjectConfigEntry? Project)> observed = [];
        workspace.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(workspace.IsProjectWorkspace) or nameof(workspace.SelectedProject))
            {
                observed.Add((_viewModel.SelectedShellPage, workspace.IsProjectWorkspace, workspace.SelectedProject));
            }
        };

        Assert.True(_viewModel.NavigateToProjectPage(destination, 7));
        Assert.DoesNotContain(draft, workspace.Projects);
        Assert.NotEmpty(observed);
        Assert.All(observed, state => Assert.Equal((ShellPage.ProjectFlashFlow, true, destination), state));
        Assert.Equal("second.json", workspace.SelectedBootConfig);
    }

    [Fact]
    public void CommandExceptions_AreReportedToTheOwningWorkspace()
    {
        var second = CreateViewModel();
        RunOnDispatcher(async () =>
        {
            try
            {
                await second.InitializeAsync();
                _viewModel.Workspace.CreateCommand(() => throw new InvalidOperationException("first workspace")).Execute(null);

                var asyncCommand = _viewModel.Workspace.CreateAsyncCommand(async _ =>
                {
                    await Task.Yield();
                    throw new InvalidOperationException("first async command");
                });
                asyncCommand.Execute(null);
                await WaitUntilAsync(() => !asyncCommand.IsRunning);

                Assert.Contains(_viewModel.SystemLog.LogEntries, entry => entry.Message.Contains("first workspace"));
                Assert.Contains(_viewModel.SystemLog.LogEntries, entry => entry.Message.Contains("first async command"));
                Assert.DoesNotContain(second.SystemLog.LogEntries, entry => entry.Message.StartsWith("命令执行失败"));
            }
            finally
            {
                await second.DisposeAsync();
            }
        });
    }

    [Fact]
    public void ClosingDuringMockFlash_WaitsForCancellationBeforeDisconnecting()
    {
        new JsonBootConfigRepository(_paths).Save("first.json", new BootConfig
        {
            Flow = [BuiltInFlowStepTemplateCatalog.FindById("session.extended")!.CreateStep(1)]
        });
        var workspace = _viewModel.Workspace;
        workspace.RefreshProjectsCommand.Execute(null);
        var session = _viewModel.ProjectFirmwareFlash.Session;
        RunOnDispatcher(async () =>
        {
            session.ConnectCommand.Execute(null);
            await WaitUntilAsync(() => session.StartFlashCommand.CanExecute(null));

            Task<bool>? exit = null;
            var connectedWhileClosing = false;
            session.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(session.DownloadStatusKind) && session.DownloadStatusKind == DiagnosticStatusKind.Running)
                {
                    exit = _viewModel.TryCloseAsync();
                    connectedWhileClosing = workspace.IsConnected && !exit.IsCompleted;
                }
            };
            session.StartFlashCommand.Execute(null);

            Assert.NotNull(exit);
            Assert.True(connectedWhileClosing);
            Assert.True(await exit.WaitAsync(TimeSpan.FromSeconds(8)));
            Assert.False(session.StartFlashCommand.IsRunning);
            Assert.False(workspace.IsConnected);
            Assert.Equal(DiagnosticStatusKind.Warning, session.DownloadStatusKind);
        });
    }

    private MainViewModel CreateViewModel()
    {
        var previousDirectory = AppConfigurationPaths.TestRootDirectory;
        AppConfigurationPaths.TestRootDirectory = _directory;
        try
        {
            var viewModel = new MainViewModel();
            Assert.Equal(_directory, viewModel.Workspace.ApplicationDataDirectory);
            return viewModel;
        }
        finally
        {
            AppConfigurationPaths.TestRootDirectory = previousDirectory;
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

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
