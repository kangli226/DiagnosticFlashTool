using System.ComponentModel;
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaveAll_BlockedReplacementKeepsProjectsAndEditor(bool create)
    {
        var before = File.ReadAllBytes(Workspace.ProjectConfigPath);
        var original = Workspace.Projects.ToArray();
        var selected = Workspace.SelectedProject;
        var open = create ? Projects.NewProjectCommand : Projects.EditProjectCommand;
        open.Execute(null);
        Projects.ProjectEditor.ProjectName = "新名称";
        Projects.ProjectEditor.BootConfigFile = "Body.json";

        using (File.Open(Workspace.ProjectConfigPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.True(Projects.SaveProjectEditorCommand.CanExecute(null));
            Projects.SaveProjectEditorCommand.Execute(null);
            Assert.Equal("项目保存失败", Workspace.StatusText);
            Assert.True(Projects.IsProjectEditorVisible);
            Assert.Equal("新名称", Projects.ProjectEditor.ProjectName);
            Assert.Same(selected, Workspace.SelectedProject);
            Assert.Equal(original, Workspace.Projects.ToArray());
            Assert.Equal(before, File.ReadAllBytes(Workspace.ProjectConfigPath));
            Assert.Empty(Directory.EnumerateFiles(_root, "*.tmp"));
        }

        Projects.SaveProjectEditorCommand.Execute(null);
        Assert.Equal("项目已保存", Workspace.StatusText);
        Assert.Contains(Workspace.ProjectRepository.LoadAll(), p => p.ProjectName == "新名称");
    }

    [Fact]
    public void SaveAll_BlockedRemovalKeepsOriginalList()
    {
        var before = File.ReadAllBytes(Workspace.ProjectConfigPath);
        var remaining = Workspace.Projects.Skip(1).ToList();
        using var locked = File.Open(Workspace.ProjectConfigPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        Assert.ThrowsAny<IOException>(() => Workspace.ProjectRepository.SaveAll(remaining));

        Assert.Equal(before, File.ReadAllBytes(Workspace.ProjectConfigPath));
        Assert.Equal(3, Workspace.Projects.Count);
        Assert.Empty(Directory.EnumerateFiles(_root, "*.tmp"));
    }

    [Fact]
    public void SaveAll_BlockedFlowCreationRemovesOnlyNewBootAndKeepsDraft()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        Flow.NewFlowCommand.Execute(null);
        Flow.NewFlowProjectName = "新流程";
        Flow.SelectedFlowProjectTemplate = "Body.json";
        Flow.ConfirmNewFlowProjectCommand.Execute(null);
        var draft = Workspace.DraftProject;
        Assert.NotNull(draft);
        var boot = Path.Combine(Workspace.FlowConfigDirectory, draft.BootConfigFile);
        var before = File.ReadAllBytes(Workspace.ProjectConfigPath);
        using (File.Open(Workspace.ProjectConfigPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Flow.SaveFlowCommand.Execute(null);
            Assert.Equal("流程保存失败", Workspace.StatusText);
            Assert.False(File.Exists(boot));
            Assert.True(File.Exists(Path.Combine(Workspace.FlowConfigDirectory, "Body.json")));
            Assert.Equal(before, File.ReadAllBytes(Workspace.ProjectConfigPath));
            Assert.Same(draft, Workspace.DraftProject);
            Assert.Same(draft, Workspace.SelectedProject);
        }

        Flow.SaveFlowCommand.Execute(null);
        Assert.Null(Workspace.DraftProject);
        Assert.True(File.Exists(boot));
        Assert.Contains(Workspace.ProjectRepository.LoadAll(), p => p.ProjectName == "新流程");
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

    [Theory]
    [InlineData("flow")]
    [InlineData("Flow")]
    [InlineData("FLOW")]
    public void SaveExistingBoot_PreservesFlowSpelling(string key)
    {
        var path = Path.Combine(Workspace.FlowConfigDirectory, "Legacy.json");
        File.WriteAllText(path, $$"""{"{{key}}":[],"scripts":[],"vendor":{"flow":"原值"} }""");
        var edited = Workspace.BootRepository.Load(path);
        edited.Flow = [Step("session.extended", 1)];

        Workspace.BootRepository.Save(path, edited);

        var saved = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal(3, saved.Count);
        Assert.Single(saved[key]!.AsArray());
        Assert.Empty(saved["scripts"]!.AsArray());
        Assert.Equal("原值", saved["vendor"]!["flow"]!.GetValue<string>());
        Assert.Equal("session.extended", Assert.Single(Workspace.BootRepository.Load(path).Flow).TemplateId);
    }

    [Theory]
    [InlineData("Flow")]
    [InlineData("flow")]
    public void SaveExistingBoot_RejectsAmbiguousFlowWithoutWriting(string secondKey)
    {
        var path = Path.Combine(Workspace.FlowConfigDirectory, "Ambiguous.json");
        var json = $$"""{"flow":[],"{{secondKey}}":[],"scripts":[]}""";
        File.WriteAllText(path, json);

        var error = Assert.Throws<InvalidDataException>(() => Workspace.BootRepository.Save(path, new BootConfig()));

        Assert.Contains("flow", error.Message);
        Assert.Equal(json, File.ReadAllText(path));
    }

    [Fact]
    public void SaveExistingBoot_BlockedReplacementKeepsOriginalAndRemovesTemporaryFile()
    {
        var path = Path.Combine(Workspace.FlowConfigDirectory, "Body.json");
        var before = File.ReadAllBytes(path);
        var edited = Workspace.BootRepository.Load(path);
        edited.Flow = [Step("session.programming", 1)];

        // 允许原地写入但不共享删除，专门模拟最后一步替换被拒绝。
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.ThrowsAny<IOException>(() => Workspace.BootRepository.Save(path, edited));
            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.Empty(Directory.EnumerateFiles(Workspace.FlowConfigDirectory, "*.tmp"));
        }

        Workspace.BootRepository.Save(path, edited);
        Assert.Equal("session.programming", Assert.Single(Workspace.BootRepository.Load(path).Flow).TemplateId);
        Assert.Empty(Directory.EnumerateFiles(Workspace.FlowConfigDirectory, "*.tmp"));
    }

    [Fact]
    public void SaveExistingBoot_ReplacesOnlyFlowAndPreservesLegacyFields()
    {
        const string fileName = "Legacy.json";
        var path = Path.Combine(Workspace.FlowConfigDirectory, fileName);
        File.WriteAllText(path, """
            {
              // 旧版 BOOT 允许注释和尾逗号
              "name": "原始配置",
              "scripts": [
                {
                  "id": "sample",
                  "code": "return value",
                  "parameterNames": ["value"],
                  "metadata": { "revision": 2, "tags": ["旧版", "保留"] },
                },
              ],
              "vendorOptions": { "enabled": true, "channels": [1, 2], "note": null },
              "flow": [
                { "id": 1, "name": "进入扩展诊断会话", "service": "0x10", "subService": "0x03" },
              ],
            }
            """);
        var options = new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };
        var before = JsonNode.Parse(File.ReadAllText(path), documentOptions: options)!.AsObject();
        var edited = Workspace.BootRepository.Load(fileName);
        Assert.Equal("进入扩展诊断会话", Assert.Single(edited.Flow).Name);

        // 让内存中的非流程字段与磁盘不同，确保保存时以原文件为准。
        edited.Name = "草稿名称";
        edited.Scripts.Clear();
        edited.ExtensionData = null;
        edited.Flow = [Step("session.programming", 1), Step("download.driver", 2)];
        Workspace.BootRepository.Save(fileName, edited);

        var reloaded = Workspace.BootRepository.Load(fileName);
        Assert.Equal(new[] { "session.programming", "download.driver" }, reloaded.Flow.Select(step => step.TemplateId));
        var after = JsonNode.Parse(File.ReadAllText(path), documentOptions: options)!.AsObject();
        Assert.True(before.Remove("flow"));
        Assert.True(after.Remove("flow"));
        Assert.True(JsonNode.DeepEquals(before, after), "保存流程时修改了 flow 以外的字段。");
    }

    [Fact]
    public void SaveFlow_DoesNotAddDefaultNameOrScriptsToMinimalBoot()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        var path = Workspace.FlowConfigFilePath;
        File.WriteAllText(path, JsonSerializer.Serialize(new { flow = new[] { Step("session.extended", 1) } }));
        Workspace.ReloadSelectedFlow();
        Assert.Equal("session.extended", Assert.Single(Flow.FlowRows).TemplateId);
        Flow.FlowRows.Add(FlowStepEditorRow.FromConfig(Step("session.programming", 2)));

        Assert.True(Flow.SaveFlowCommand.CanExecute(null));
        Flow.SaveFlowCommand.Execute(null);

        Assert.True(Workspace.StatusKind == DiagnosticStatusKind.Success, Workspace.StatusText);
        var saved = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        Assert.Equal("flow", Assert.Single(saved).Key);
        Workspace.ReloadSelectedFlow();
        Assert.Equal(new[] { "session.extended", "session.programming" }, Flow.FlowRows.Select(row => row.TemplateId));
    }

    [Fact]
    public void FlowValidationAndSave_UseStepIdsForDependentSteps()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        Flow.FlowRows[1].CrcAlgorithm = "CRC32";
        var check = FlowStepEditorRow.FromConfig(Step("routine.crc.driver", 3));
        check.ExtendText = "0xF2, 0x03, ${driver.crc:u32be}";
        // 校验节点依赖下载结果，将它放在集合首位以区分集合顺序与执行顺序。
        Flow.FlowRows.Insert(0, check);

        Flow.ValidateFlowCommand.Execute(null);
        Assert.Equal(DiagnosticStatusKind.Success, Flow.FlowValidationStateKind);
        Flow.SaveFlowCommand.Execute(null);
        Assert.True(Workspace.StatusKind == DiagnosticStatusKind.Success, Workspace.StatusText);

        var saved = Workspace.BootRepository.Load("Gateway.json").Flow;
        Assert.Equal(new[] { 1, 2, 3 }, saved.Select(step => step.Id));
        Assert.Equal(new[] { "session.programming", "download.driver", "routine.crc.driver" },
            saved.Select(step => step.TemplateId));
        Assert.Equal("CRC32", saved[1].CrcAlgorithm);
        Assert.Contains("${driver.crc:u32be}", saved[2].Extend);
    }

    [Fact]
    public void DuplicateFlowIds_BlockSaveAndKeepOriginalFile()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        var path = Workspace.FlowConfigFilePath;
        var original = File.ReadAllBytes(path);
        Flow.FlowRows[1].Id = Flow.FlowRows[0].Id;

        Flow.ValidateFlowCommand.Execute(null);
        Assert.Contains(Flow.FlowValidationLines, line => line.IsError && line.Text.Contains("ID 重复"));
        Flow.SaveFlowCommand.Execute(null);

        Assert.Equal(DiagnosticStatusKind.Error, Workspace.StatusKind);
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.True(Workspace.HasPendingChanges);
    }

    [Fact]
    public void FlowChanges_IgnoreRowOrderAndClearWhenEditsAreReverted()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        var download = Flow.FlowRows[1];
        Flow.FlowRows.Move(1, 0);
        Assert.False(Workspace.HasPendingChanges);

        download.CrcAlgorithm = "CRC32";
        Assert.True(Workspace.HasPendingChanges);
        download.CrcAlgorithm = string.Empty;
        Assert.False(Workspace.HasPendingChanges);
    }

    [Fact]
    public void FlowNavigation_CancelKeepsDraftAndSavingPreventsAnotherPrompt()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        var prompts = 0;
        Flow.ConfirmLeave = (_, _) =>
        {
            prompts++;
            return UnsavedChangesChoice.Cancel;
        };
        var reset = FlowStepEditorRow.FromConfig(Step("reset.hard", 3));
        Flow.FlowRows.Add(reset);
        _main.SelectedShellPage = ShellPage.ProjectConfig;
        Assert.Equal(1, prompts);
        Assert.Equal(ShellPage.FlowConfig, _main.SelectedShellPage);
        Assert.Same(reset, Flow.FlowRows.Last());

        Flow.SaveFlowCommand.Execute(null);
        Assert.Equal("reset.hard", Workspace.BootRepository.Load("Gateway.json").Flow.Last().TemplateId);
        Assert.False(Workspace.HasPendingChanges);
        _main.SelectedShellPage = ShellPage.ProjectConfig;
        Assert.Equal(ShellPage.ProjectConfig, _main.SelectedShellPage);
        Assert.Equal(1, prompts);
    }

    [Fact]
    public void NewFlowProject_InputChangesClearErrorsAndNotifyConfirmationState()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        Flow.NewFlowCommand.Execute(null);
        var confirm = Flow.ConfirmNewFlowProjectCommand;
        var canConfirm = confirm.CanExecute(null);
        confirm.CanExecuteChanged += (_, _) => canConfirm = confirm.CanExecute(null);
        var blankStates = new List<bool>();
        Flow.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(Flow.CreateBlankFlowProject))
                blankStates.Add(Flow.CreateBlankFlowProject);
        };

        Assert.False(canConfirm);
        Flow.NewFlowProjectName = "网关 GW";
        Assert.True(canConfirm);
        confirm.Execute(null);
        Assert.NotEmpty(Flow.NewFlowProjectValidationText);
        Flow.SelectedFlowProjectTemplate = null;
        Assert.Empty(Flow.NewFlowProjectValidationText);
        Assert.False(canConfirm);

        Flow.CreateBlankFlowProject = true;
        Assert.True(canConfirm);
        confirm.Execute(null);
        Assert.NotEmpty(Flow.NewFlowProjectValidationText);
        Flow.CreateFlowProjectFromTemplate = true;
        Assert.Empty(Flow.NewFlowProjectValidationText);
        Assert.False(canConfirm);
        Assert.Equal(new[] { true, false }, blankStates);

        Flow.SelectedFlowProjectTemplate = "Body.json";
        Assert.True(canConfirm);
        confirm.Execute(null);
        Assert.NotEmpty(Flow.NewFlowProjectValidationText);
        Flow.NewFlowProjectName = string.Empty;
        Assert.Empty(Flow.NewFlowProjectValidationText);
        Assert.False(canConfirm);
    }

    [Fact]
    public void FlowInput_EmptyFlowHasOneErrorAndCannotBeSaved()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        Flow.FlowRows.Clear();
        Flow.ValidateFlowCommand.Execute(null);
        var issue = Assert.Single(Flow.FlowValidationLines);
        Assert.True(issue.IsError);
        Assert.Equal("流程中未配置节点。", issue.Text);
        Assert.False(Flow.SaveFlowCommand.CanExecute(null));
    }

    [Fact]
    public void FlowInput_ReportsMissingNameAndInvalidServicesOnTheirOwnStep()
    {
        _main.SelectedShellPage = ShellPage.FlowConfig;
        var row = Flow.FlowRows[0];
        row.Name = " ";
        row.Service = "";
        row.SubService = "ZZ";
        Flow.ValidateFlowCommand.Execute(null);
        Assert.Contains(Flow.FlowValidationLines, line => line.StepId == 1 && line.Text == "名称不能为空。");
        Assert.Contains(Flow.FlowValidationLines, line => line.StepId == 1 && line.Text == "服务不能为空。");
        Assert.Contains(Flow.FlowValidationLines, line => line.StepId == 1 && line.Text == "子服务必须是单字节十六进制值。");
        Assert.DoesNotContain(Flow.FlowValidationLines, line => line.StepId == 2 && line.Text == "服务不能为空。");

        row.Service = "ZZ";
        Flow.ValidateFlowCommand.Execute(null);
        Assert.Contains(Flow.FlowValidationLines, line => line.StepId == 1 && line.Text == "服务必须是单字节十六进制值。");
        Assert.DoesNotContain(Flow.FlowValidationLines, line => line.Text == "服务不能为空。");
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

    [Fact]
    public void ChangeDataDirectory_LoadsMatchingProjectAndUpdatesStartupLocation()
    {
        var target = CreateAlternateConfiguration();
        var selected = Workspace.SelectedProject;
        var originalProjects = Workspace.ProjectConfigPath;
        var originalSettings = Workspace.Paths.SettingsFilePath;
        var projects = File.ReadAllBytes(originalProjects);
        var settings = File.ReadAllBytes(originalSettings);

        Assert.True(ChangeDataDirectory(target), Workspace.StatusText);

        Assert.Equal(DiagnosticStatusKind.Success, Workspace.StatusKind);
        Assert.Equal(target.ApplicationDataDirectory, Workspace.ApplicationDataDirectory);
        Assert.Equal(target.ProjectConfigPath, Workspace.ProjectConfigPath);
        Assert.Equal(target.BootConfigDirectory, Workspace.FlowConfigDirectory);
        Assert.Equal(target.ScriptDirectory, Workspace.ScriptRootText);
        Assert.Equal(new[] { "目标项目", "网关 GW" }, Workspace.Projects.Select(project => project.ProjectName));
        Assert.NotSame(selected, Workspace.SelectedProject);
        Assert.Same(Workspace.Projects[1], Workspace.SelectedProject);
        Assert.Equal(Path.Combine(target.BootConfigDirectory, "Target.json"), Workspace.FlowConfigFilePath);
        Assert.Equal("session.default", Assert.Single(Flow.FlowRows).TemplateId);
        Assert.Equal(target.ApplicationDataDirectory, new JsonDataLocationRepository(target).Load());
        var saved = new JsonAppSettingsRepository(target).Load(allowLegacy: false).Settings;
        Assert.NotNull(saved);
        Assert.Equal("系统管理员", saved.UserRole);
        Assert.Equal("Mock", saved.SelectedDeviceType);
        Assert.Equal(projects, File.ReadAllBytes(originalProjects));
        Assert.Equal(settings, File.ReadAllBytes(originalSettings));
    }

    [Fact]
    public void ChangeDataDirectory_InvalidProjectFileKeepsCurrentConfiguration()
    {
        var target = CreateAlternateConfiguration();
        var selected = Workspace.SelectedProject;
        File.WriteAllText(target.ProjectConfigPath, "[");

        Assert.False(ChangeDataDirectory(target));

        Assert.Equal(DiagnosticStatusKind.Error, Workspace.StatusKind);
        Assert.False(string.IsNullOrWhiteSpace(Workspace.ConfigurationError));
        AssertOriginalConfiguration(selected);
        Assert.False(File.Exists(target.ApplicationDataLocationFilePath));
        Assert.False(File.Exists(target.SettingsFilePath));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangeDataDirectory_LockedStartupLocationRollsBackTargetSettings(bool hasSettings)
    {
        var target = CreateAlternateConfiguration();
        var selected = Workspace.SelectedProject;
        var location = new JsonDataLocationRepository(target);
        location.Save(_root);
        var original = """{"UserRole":"普通用户", "备注":"原有设置"}"""u8.ToArray();
        if (hasSettings)
        {
            File.WriteAllBytes(target.SettingsFilePath, original);
        }

        // 仅禁止替换入口文件，让目标设置能先写入，再触发回滚。
        using (File.Open(target.ApplicationDataLocationFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(ChangeDataDirectory(target));
        }

        Assert.Equal(DiagnosticStatusKind.Error, Workspace.StatusKind);
        AssertOriginalConfiguration(selected);
        Assert.Equal(_root, location.Load());
        if (hasSettings)
        {
            Assert.Equal(original, File.ReadAllBytes(target.SettingsFilePath));
        }
        else
        {
            Assert.False(File.Exists(target.SettingsFilePath));
        }
        Assert.Empty(Directory.EnumerateFiles(_root, "*.tmp", SearchOption.AllDirectories));

        Assert.True(ChangeDataDirectory(target), Workspace.StatusText);
        Assert.Equal(target.ApplicationDataDirectory, location.Load());
        Assert.Null(Workspace.ConfigurationError);
    }

    [Fact]
    public void ChangeDataDirectory_CancelDuringLoadingKeepsSelectionAndRestoresCommands()
    {
        var target = CreateAlternateConfiguration();
        var selected = Workspace.SelectedProject;
        using var cancellation = new CancellationTokenSource();
        Workspace.PropertyChanged += CancelWhenLoading;
        try
        {
            Assert.False(ChangeDataDirectory(target, cancellation.Token));
        }
        finally
        {
            Workspace.PropertyChanged -= CancelWhenLoading;
        }

        Assert.True(cancellation.IsCancellationRequested);
        Assert.Equal(DiagnosticStatusKind.Neutral, Workspace.StatusKind);
        Assert.Null(Workspace.ConfigurationError);
        AssertOriginalConfiguration(selected);
        Assert.False(File.Exists(target.ApplicationDataLocationFilePath));
        Assert.False(File.Exists(target.SettingsFilePath));

        void CancelWhenLoading(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(Workspace.IsLoadingConfiguration) && Workspace.IsLoadingConfiguration)
            {
                Assert.True(Workspace.IsBusy);
                Assert.False(Workspace.CanEditSettings);
                Assert.False(Workspace.RefreshProjectsCommand.CanExecute(null));
                cancellation.Cancel();
            }
        }
    }

    private AppConfigurationPaths CreateAlternateConfiguration()
    {
        Assert.Equal(_root, Workspace.Paths.DefaultApplicationDataDirectory);
        var target = new AppConfigurationPaths
        {
            RootDirectory = _root,
            DefaultApplicationDataDirectory = _root,
            ConfigDirectoryOverride = Path.Combine(_root, "alternate")
        };
        new JsonBootConfigRepository(target).Save("Target.json", new BootConfig
        {
            Name = "目标流程",
            Flow = [Step("session.default", 1)]
        });
        new JsonProjectConfigRepository(target).SaveAll([
            new() { ProjectName = "目标项目", BootConfigFile = "Target.json" },
            new() { ProjectName = "网关 GW", BootConfigFile = "Target.json" }
        ]);
        return target;
    }

    private bool ChangeDataDirectory(AppConfigurationPaths target, CancellationToken cancellationToken = default)
    {
        var changed = false;
        Dispatch(async () =>
        {
            changed = await Workspace.ChangeConfigurationPathAsync(
                WorkspaceViewModel.ConfigurationPathKind.ApplicationDataDirectory,
                target.ApplicationDataDirectory, cancellationToken);
        });
        return changed;
    }

    private void AssertOriginalConfiguration(ProjectConfigEntry? selected)
    {
        Assert.Equal(_root, Workspace.ApplicationDataDirectory);
        Assert.Equal(Path.Combine(_root, "projects.json"), Workspace.ProjectConfigPath);
        Assert.Equal(Path.Combine(_root, "Boot", "Gateway.json"), Workspace.FlowConfigFilePath);
        Assert.Same(selected, Workspace.SelectedProject);
        Assert.Equal(new[] { "网关 GW", "车身 BCM", "仪表" }, Workspace.Projects.Select(project => project.ProjectName));
        Assert.Equal(new[] { "session.programming", "download.driver" }, Flow.FlowRows.Select(row => row.TemplateId));
        Assert.False(Workspace.IsLoadingConfiguration);
        Assert.False(Workspace.IsBusy);
        Assert.True(Workspace.CanEditSettings);
        Assert.True(Workspace.CanManageProjects);
        Assert.True(Workspace.RefreshProjectsCommand.CanExecute(null));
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
