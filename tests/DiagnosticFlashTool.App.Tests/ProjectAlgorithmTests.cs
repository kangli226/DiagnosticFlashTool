using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Application;
using DiagnosticFlashTool.Core.Algorithms;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Firmware;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Infrastructure.Configuration;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

public sealed class ProjectAlgorithmTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("DiagnosticFlashTool.ProjectAlgorithms-").FullName;
    private readonly MainViewModel _main;
    private readonly AppConfigurationPaths _paths;
    private UnsavedChangesChoice _choice = UnsavedChangesChoice.Cancel;
    private AlgorithmConfigViewModel Page => _main.AlgorithmConfig;
    private WorkspaceViewModel Workspace => _main.Workspace;
    private ProjectConfigEntry Current => Workspace.SelectedProject!;
    private FlowConfigViewModel Flow => _main.FlowConfig;
    private string BootPath => Path.Combine(_paths.BootConfigDirectory, "shared.json");

    public ProjectAlgorithmTests()
    {
        var previous = AppConfigurationPaths.TestRootDirectory;
        AppConfigurationPaths.TestRootDirectory = _root;
        try
        {
            _paths = new();
            File.WriteAllText(_paths.SettingsFilePath, """
                {"UserRole":"系统管理员","SelectedDeviceType":"Mock","LogFileEnabled":false}
                """);
            new JsonBootConfigRepository(_paths).Save("shared.json", new BootConfig
            {
                Name = "共享流程",
                Flow = [Step("session.programming", 1), Step("download.driver", 2)]
            });
            new JsonProjectConfigRepository(_paths).SaveAll([
                new() { ProjectName = "项目 A", BootConfigFile = "shared.json" },
                new() { ProjectName = "项目 B", BootConfigFile = "shared.json",
                    CrcAlgorithms = [new() { AlgorithmName = "CRC_B" }] }
            ]);
            _main = new MainViewModel((_, _) => _choice);
        }
        finally
        {
            AppConfigurationPaths.TestRootDirectory = previous;
        }
        Dispatch(() => _main.InitializeAsync());
        _main.SelectedShellPage = ShellPage.AlgorithmConfig;
        Assert.Equal(ShellPage.AlgorithmConfig, _main.SelectedShellPage);
    }

    [Theory]
    [InlineData(16, "1021", "FFFF", "0", false, 0x29B1u)]
    [InlineData(16, "3D65", "0000", "FFFF", true, 0xEA82u)]
    [InlineData(32, "0x04C11DB7", "FFFFFFFF", "FFFFFFFF", true, 0xCBF43926u)]
    [InlineData(32, "04C11DB7", "FFFFFFFF", "0", false, 0x0376E6E7u)]
    public void Crc_StandardCheckValues(int width, string poly, string initial, string xor, bool reflect, uint check)
    {
        var algorithm = new ConfiguredCrcAlgorithm(new()
        {
            AlgorithmName = "Test", WidthBits = width, Polynomial = poly, InitialValue = initial, XorOut = xor,
            ReflectInput = reflect, ReflectOutput = reflect
        });
        Assert.Equal(check, algorithm.Compute("123456789"u8));
    }

    [Fact]
    public void Crud_PersistsOnlyProjectAlgorithmsAndUpdatesFlowImmediately()
    {
        var boot = File.ReadAllText(BootPath);
        var projects = JsonNode.Parse(File.ReadAllText(_paths.ProjectConfigPath))!.AsArray();
        projects[0]!["Custom"] = 42;
        File.WriteAllText(_paths.ProjectConfigPath, projects.ToJsonString());
        Assert.Equal(3, Page.Rows.Count);
        Assert.False(Page.DeleteCommand.CanExecute(null));
        var editor = AddCrc("CRC_A");
        Assert.False(editor.ShowDelete);
        Assert.False(Page.DeleteCommand.CanExecute(null));
        editor.Expected = "29B1";
        Page.CheckCommand.Execute(null);
        Assert.Contains("与预期一致", Page.Feedback);
        editor.Expected = "ABCD";
        Page.CheckCommand.Execute(null);
        Assert.Equal(DiagnosticStatusKind.Error, Page.FeedbackKind);
        Page.SaveCommand.Execute(null);
        Assert.Same(editor, Page.Editor);
        editor.Expected = "";
        Page.SaveCommand.Execute(null);
        Assert.False(Page.ShowEditor, Page.Feedback);
        Assert.Contains("CRC_A", Flow.FlowCrcAlgorithmOptions);
        Assert.DoesNotContain("CRC_B", Flow.FlowCrcAlgorithmOptions);

        Find("CRC_A").EditCommand.Execute(null);
        Page.Editor!.Name = "CRC_NEW";
        Page.Editor.Remark = "下载";
        Page.SaveCommand.Execute(null);
        Assert.DoesNotContain("CRC_A", Flow.FlowCrcAlgorithmOptions);
        Assert.Contains("CRC_NEW", Flow.FlowCrcAlgorithmOptions);
        var saved = Assert.Single(Workspace.ProjectRepository.LoadAll()[0].CrcAlgorithms!);
        Assert.Equal("下载", saved.Remark);
        Assert.Equal("CRC_NEW", saved.AlgorithmName);

        Find("CRC_NEW").EditCommand.Execute(null);
        var details = Page.Editor!;
        Assert.True(details.ShowDelete);
        Page.DeleteCommand.Execute(null);
        Assert.True(Page.IsDeleting);
        Assert.False(Page.DeleteCommand.CanExecute(null));
        Assert.False(Page.SaveCommand.CanExecute(null));
        Page.DismissCommand.Execute(null);
        Assert.Same(details, Page.Editor);
        Assert.NotNull(Current.CrcAlgorithms);
        Page.DeleteCommand.Execute(null);
        Page.ConfirmDeleteCommand.Execute(null);
        Assert.False(Page.IsDeleting, Page.DeleteError);
        Assert.False(Page.ShowEditor);
        Assert.False(Page.ConfirmDeleteCommand.CanExecute(null));
        Assert.Null(Workspace.ProjectRepository.LoadAll()[0].CrcAlgorithms);
        Assert.DoesNotContain("CRC_NEW", Flow.FlowCrcAlgorithmOptions);
        var after = JsonNode.Parse(File.ReadAllText(_paths.ProjectConfigPath))!;
        Assert.Equal(42, after[0]!["Custom"]!.GetValue<int>());
        Assert.True(JsonNode.DeepEquals(projects[1], after[1]));
        Assert.Equal(boot, File.ReadAllText(BootPath));
    }

    [Fact]
    public void Details_FollowCurrentProjectAndAllowDeletionOnlyForExistingProjectAlgorithms()
    {
        var builtIn = Page.Rows.First();
        builtIn.EditCommand.Execute(null);
        Assert.False(Page.Editor!.Editable);
        Assert.False(Page.Editor.ShowDelete);
        Assert.False(Page.DeleteCommand.CanExecute(null));
        Assert.False(Page.SaveCommand.CanExecute(null));
        Page.CloseEditorCommand.Execute(null);

        var first = Current;
        Workspace.SelectedProject = Workspace.Projects[1];
        Assert.False(builtIn.EditCommand.CanExecute(null));
        var local = Find("CRC_B");
        local.EditCommand.Execute(null);
        Assert.Same(local, Page.Editor!.Original);
        Assert.True(Page.DeleteCommand.CanExecute(null));
        Page.DeleteCommand.Execute(null);
        Workspace.SelectedProject = first;
        Assert.False(Page.ShowEditor);
        Assert.False(Page.IsDeleting);
        Assert.False(Page.ConfirmDeleteCommand.CanExecute(null));
        Assert.DoesNotContain(Page.Rows, item => item.Name == "CRC_B");
        Assert.Equal("CRC_B", Assert.Single(Workspace.Projects[1].CrcAlgorithms!).AlgorithmName);
    }

    [Fact]
    public void Details_SwitchBetweenRowsWithoutReplacingDraftOrPendingDeletion()
    {
        Workspace.SelectedProject = Workspace.Projects[1];
        var builtIn = Find("CRC32");
        var local = Find("CRC_B");
        builtIn.EditCommand.Execute(null);
        local.EditCommand.Execute(null);
        Assert.Same(local, Page.Editor!.Original);
        Assert.True(Page.DeleteCommand.CanExecute(null));
        Page.DeleteCommand.Execute(null);
        Assert.False(builtIn.EditCommand.CanExecute(null));
        Page.DismissCommand.Execute(null);
        builtIn.EditCommand.Execute(null);
        Assert.Same(builtIn, Page.Editor!.Original);
        Assert.False(Page.DeleteCommand.CanExecute(null));

        local.EditCommand.Execute(null);
        Page.Editor!.Remark = "保留修改";
        builtIn.EditCommand.Execute(null);
        Assert.Same(local, Page.Editor.Original);
        Assert.Equal("保留修改", Page.Editor.Remark);
        Assert.Contains("保存或取消", Page.ListHint);
        _choice = UnsavedChangesChoice.Discard;
        Page.CloseEditorCommand.Execute(null);
        Page.AddCommand.Execute(null);
        Assert.False(builtIn.EditCommand.CanExecute(null));
        Assert.Null(Page.Editor!.Original);
        Page.CloseEditorCommand.Execute(null);
        Assert.True(builtIn.EditCommand.CanExecute(null));
    }

    [Fact]
    public void Delete_UsesOriginalItemAfterRenamingAndFilteringAndKeepsDraftOnCancel()
    {
        AddCrc("FIRST");
        Page.SaveCommand.Execute(null);
        AddCrc("SECOND");
        Page.SaveCommand.Execute(null);

        Find("FIRST").EditCommand.Execute(null);
        Page.Editor!.Name = "SECOND";
        Page.CheckCommand.Execute(null);
        var feedback = Page.Feedback;
        Page.SearchText = "SECOND";
        Assert.Equal("SECOND", Assert.Single(Page.Rows).Name);
        Page.DeleteCommand.Execute(null);
        Assert.Equal("FIRST", Page.Editor.Original!.Name);
        Page.DismissCommand.Execute(null);
        Assert.Equal("SECOND", Page.Editor.Name);
        Assert.Equal(feedback, Page.Feedback);
        Assert.True(Workspace.HasPendingChanges);
        Page.DeleteCommand.Execute(null);
        Page.ConfirmDeleteCommand.Execute(null);
        Assert.False(Workspace.HasPendingChanges);
        Assert.Equal("SECOND", Assert.Single(Current.CrcAlgorithms!).AlgorithmName);
    }

    [Fact]
    public void Validation_RejectsReservedNameAndBadParametersAndRetainsDraftOnConflict()
    {
        var editor = AddCrc("crc32");
        Page.SaveCommand.Execute(null);
        Assert.Contains("名称", Page.Feedback);
        editor.Name = "USER";
        editor.Polynomial = "0000";
        Page.SaveCommand.Execute(null);
        Assert.Contains("多项式", Page.Feedback);
        editor.Polynomial = "1021";
        editor.InitialValue = "10000";
        Page.SaveCommand.Execute(null);
        Assert.Contains("初始值", Page.Feedback);
        editor.InitialValue = "FFFF";
        var projects = Workspace.ProjectRepository.LoadAll();
        projects[0].CrcAlgorithms = [new() { AlgorithmName = "external" }];
        Workspace.ProjectRepository.SaveAll(projects);
        Page.SaveCommand.Execute(null);
        Assert.Same(editor, Page.Editor);
        Assert.Contains("重新加载", Page.Feedback);
        Assert.Null(Current.CrcAlgorithms);
        Assert.Equal("external", Workspace.ProjectRepository.LoadAll()[0].CrcAlgorithms![0].AlgorithmName);
    }

    [Fact]
    public void Save_MissingProjectFileRetainsDraftAndIdentifiesTheProjectError()
    {
        var editor = AddCrc("LOCAL");
        File.Delete(_paths.ProjectConfigPath);
        Page.SaveCommand.Execute(null);
        Assert.Same(editor, Page.Editor);
        Assert.Contains("找不到项目配置文件", Page.Feedback);
        Assert.Null(Current.CrcAlgorithms);
        Assert.False(File.Exists(_paths.ProjectConfigPath));
    }

    [Fact]
    public void FlowRoundTrip_PreservesUnsavedRowsAndProtectsReferences()
    {
        AddCrc("LOCAL");
        Page.SaveCommand.Execute(null);
        _main.OpenActiveProjectFlowConfigCommand.Execute(null);
        var row = Flow.FlowRows[1];
        row.CrcAlgorithm = "local";
        var verification = Step("routine.crc.driver", 3);
        verification.Extend = ["0xFF", "0x01", "${driver.crc:u16be}"];
        Flow.FlowRows.Add(FlowStepEditorRow.FromConfig(verification));
        _main.OpenAlgorithmConfigCommand.Execute(null);
        Assert.Equal(ShellPage.AlgorithmConfig, _main.SelectedShellPage);
        var used = Find("LOCAL");
        Assert.Contains("草稿", used.Impact);
        used.EditCommand.Execute(null);
        Assert.False(Page.Editor!.CanRename);
        Assert.True(Page.Editor.ShowDelete);
        Assert.False(Page.DeleteCommand.CanExecute(null));
        Page.Editor.Remark = "更新备注";
        Page.SaveCommand.Execute(null);
        _main.OpenActiveProjectFlowConfigCommand.Execute(null);
        Assert.Equal(ShellPage.FlowConfig, _main.SelectedShellPage);
        Assert.Same(row, Flow.FlowRows[1]);
        Assert.Equal("local", row.CrcAlgorithm);
        Assert.Equal(3, Flow.FlowRows.Count);
        Assert.DoesNotContain("local", File.ReadAllText(BootPath));
        Assert.True(Workspace.HasPendingChanges);
        Flow.SaveFlowCommand.Execute(null);
        Assert.False(Workspace.HasPendingChanges);
        Assert.Equal("local", Workspace.BootRepository.Load("shared.json").Flow[1].CrcAlgorithm);
    }

    [Fact]
    public void Delete_RechecksSavedBootAndFailsClosedWhenUnreadable()
    {
        AddCrc("LOCAL");
        Page.SaveCommand.Execute(null);
        Find("LOCAL").EditCommand.Execute(null);
        Page.DeleteCommand.Execute(null);
        var boot = Workspace.BootRepository.Load("shared.json");
        boot.Flow[1].CrcAlgorithm = "local";
        Workspace.BootRepository.Save("shared.json", boot);
        Page.ConfirmDeleteCommand.Execute(null);
        Assert.True(Page.IsDeleting);
        Assert.Contains("引用", Page.DeleteError);
        File.Delete(BootPath);
        Page.ConfirmDeleteCommand.Execute(null);
        Assert.NotNull(Workspace.ProjectRepository.LoadAll()[0].CrcAlgorithms);
        Page.DismissCommand.Execute(null);
        Assert.True(Page.ShowEditor);
        Page.CloseEditorCommand.Execute(null);
        Workspace.ReloadSelectedFlow();
        Assert.False(Find("LOCAL").CanDelete);
        Assert.Equal("未确认", Find("LOCAL").References);
        Find("LOCAL").EditCommand.Execute(null);
        Assert.False(Page.DeleteCommand.CanExecute(null));
    }

    [Fact]
    public void ProjectForm_PreservesAlgorithmListsAndSearchFilters()
    {
        Current.SeedKeyDll = new() { AlgorithmName = "First", DllPath = "one.dll" };
        Current.AdditionalSeedKeyDlls = [new() { AlgorithmName = "Second", DllPath = "two.dll" }];
        Current.CrcAlgorithms = [new() { AlgorithmName = "DriverCRC" }];
        Workspace.ProjectRepository.SaveAll(Workspace.Projects);
        _main.SelectedShellPage = ShellPage.ProjectConfig;
        var page = _main.ProjectConfig;
        page.EditProjectCommand.Execute(null);
        page.ProjectEditor.BaudRate = "250K";
        page.SaveProjectEditorCommand.Execute(null);
        var loaded = Workspace.ProjectRepository.LoadAll()[0];
        Assert.Equal("250K", loaded.BaudRate);
        Assert.Equal(2, loaded.GetSeedKeyDlls().Count());
        Assert.Equal("DriverCRC", Assert.Single(loaded.CrcAlgorithms!).AlgorithmName);
        Dispatch(async () =>
        {
            _main.SelectedShellPage = ShellPage.AlgorithmConfig;
            await WaitForChecks();
            Page.SourceIndex = 2;
            Page.OnlyErrors = true;
            Page.SearchText = "TWO.DLL";
            Assert.Equal("Second", Assert.Single(Page.Rows).Name);
            Assert.Equal(new[] { 1, 1, 0 }, Page.Filters.Select(filter => filter.Count));
            Page.ClearCommand.Execute(null);
            Assert.Equal(6, Page.Rows.Count);
        });
    }

    [Fact]
    public void SwitchAndPermissions_HonorUnsavedChangesBusyAndRole()
    {
        var original = Current;
        var editor = AddCrc("pending");
        Workspace.SelectedProject = Workspace.Projects[1];
        Assert.Same(original, Current);
        Assert.Same(editor, Page.Editor);
        _choice = UnsavedChangesChoice.Save;
        Workspace.SelectedProject = Workspace.Projects[1];
        Assert.NotSame(original, Current);
        Assert.False(Page.ShowEditor);
        Assert.Equal("pending", Assert.Single(original.CrcAlgorithms!).AlgorithmName);
        AddCrc("discard");
        _choice = UnsavedChangesChoice.Discard;
        Workspace.SelectedProject = original;
        Assert.False(Page.ShowEditor);
        Workspace.IsBusy = true;
        Assert.False(Page.AddCommand.CanExecute(null));
        Assert.False(Find("pending").EditCommand.CanExecute(null));
        Workspace.IsBusy = false;
        Find("pending").EditCommand.Execute(null);
        Assert.True(Page.DeleteCommand.CanExecute(null));
        Workspace.IsBusy = true;
        Assert.False(Page.DeleteCommand.CanExecute(null));
        Workspace.IsBusy = false;
        Workspace.SelectedUserRole = "普通用户";
        Assert.False(Page.DeleteCommand.CanExecute(null));
        Assert.False(Page.SaveCommand.CanExecute(null));
        Assert.False(Page.AddCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NewProject_AlgorithmsFollowFlowDraftLifetime(bool save)
    {
        _main.OpenActiveProjectFlowConfigCommand.Execute(null);
        Flow.NewFlowCommand.Execute(null);
        Flow.NewFlowProjectName = "新项目";
        Flow.CreateFlowProjectFromTemplate = true;
        Flow.SelectedFlowProjectTemplate = "shared.json";
        Flow.ConfirmNewFlowProjectCommand.Execute(null);
        Assert.True(Workspace.IsProjectFlowDraft);
        _main.OpenAlgorithmConfigCommand.Execute(null);
        Assert.Equal("新项目", Current.ProjectName);
        Assert.True(Workspace.IsProjectFlowDraft);
        AddCrc("DRAFT");
        Page.SaveCommand.Execute(null);
        Assert.False(Page.ShowEditor, Page.Feedback);
        Assert.Equal(2, Workspace.ProjectRepository.LoadAll().Count);
        _main.OpenActiveProjectFlowConfigCommand.Execute(null);
        Assert.Contains("DRAFT", Flow.FlowCrcAlgorithmOptions);
        if (save)
        {
            Flow.SaveFlowCommand.Execute(null);
            Assert.False(Workspace.IsProjectFlowDraft);
            Assert.Equal("DRAFT", Workspace.ProjectRepository.LoadAll().Last().CrcAlgorithms![0].AlgorithmName);
        }
        else
        {
            _choice = UnsavedChangesChoice.Discard;
            _main.SelectedShellPage = ShellPage.ProjectConfig;
            Assert.False(Workspace.IsProjectFlowDraft);
            Assert.Equal(2, Workspace.ProjectRepository.LoadAll().Count);
            Assert.DoesNotContain("DRAFT", Flow.FlowCrcAlgorithmOptions);
        }
    }

    [Fact]
    public void Dlls_KeepLegacySettingsAndInspectFilesWithoutLoadingThem()
    {
        Dispatch(async () =>
        {
            // 仅用系统文件作为 PE 格式样本，绝不调用其中的函数。
            var file = Path.Combine(_root, "sample.dll");
            File.Copy(Path.Combine(Environment.SystemDirectory, "version.dll"), file);
            Current.SeedKeyDll = new()
            {
                AlgorithmName = "Legacy", DllPath = "sample.dll", Variant = "V", Options = "O", SecurityLevel = "10"
            };
            Workspace.ProjectRepository.SaveAll(Workspace.Projects);
            Workspace.ReloadSelectedFlow();
            await WaitForChecks();
            Find("Legacy").EditCommand.Execute(null);
            Assert.Equal("0A", Page.Editor!.SecurityLevel);
            Page.Editor.Remark = "首条";
            Page.SaveCommand.Execute(null);
            await WaitForChecks();
            Assert.Equal("V", Current.SeedKeyDll!.Variant);
            Assert.Equal("O", Current.SeedKeyDll.Options);
            Page.AddCommand.Execute(null);
            Page.Editor!.Name = "Second";
            Page.Editor.DllPath = "missing.dll";
            Page.SaveCommand.Execute(null);
            Assert.Contains("找不到", Page.Feedback);
            Page.Editor.DllPath = "sample.dll";
            Page.CheckCommand.Execute(null);
            Assert.Contains("未执行", Page.Feedback);
            Page.SaveCommand.Execute(null);
            await WaitForChecks();

            var loaded = Workspace.ProjectRepository.LoadAll()[0];
            Assert.Equal(new[] { "Legacy", "Second" }, loaded.GetSeedKeyDlls().Select(entry => entry.AlgorithmName));
            Assert.Contains("Legacy", Flow.FlowSecurityAlgorithmOptions);
            Assert.Contains("Second", Flow.FlowSecurityAlgorithmOptions);
            var boot = new BootConfig
            {
                Flow = [Step("security.level1.seed", 1), Step("security.level1.key", 2),
                    Step("security.level3.seed", 3), Step("security.level3.key", 4)]
            };
            boot.Flow[1].SecurityAlgorithm = "legacy";
            boot.Flow[3].SecurityAlgorithm = "SECOND";
            var validator = new BootFlowValidator(Workspace);
            var issues = validator.ValidateAppFlow(boot, loaded, out var registries);
            Assert.DoesNotContain(issues, issue => issue.Kind == FlashFlowIssueKind.Error);
            Assert.True(registries.Security.IsRegistered("Second"));
            Assert.True(registries.Security.IsRegistered("Legacy"));
            Find("Legacy").EditCommand.Execute(null);
            Page.DeleteCommand.Execute(null);
            Page.ConfirmDeleteCommand.Execute(null);
            await WaitForChecks();
            Assert.Equal("Second", Current.SeedKeyDll!.AlgorithmName);
            Assert.Null(Current.AdditionalSeedKeyDlls);
            Assert.True(File.Exists(file));

            File.WriteAllText(file, "invalid PE");
            Page.RecheckCommand.Execute(null);
            await WaitForChecks();
            Page.OnlyErrors = true;
            Assert.Equal("Second", Assert.Single(Page.Rows).Name);
            Assert.Contains(validator.ValidateAppFlow(boot, loaded, out _),
                issue => issue.Kind == FlashFlowIssueKind.Error && issue.Message.Contains("DLL"));
            Assert.DoesNotContain(validator.ValidateAppFlow(Workspace.BootRepository.Load("shared.json"), loaded, out _),
                issue => issue.Kind == FlashFlowIssueKind.Error);
        });
    }

    [Fact]
    public void MockFlash_UsesTheValidatedProjectCrcForDownloadAndVerification()
    {
        Dispatch(async () =>
        {
            AddCrc("CRC_A");
            Page.SaveCommand.Execute(null);
            var download = Step("download.driver", 1);
            download.CrcAlgorithm = "crc_a";
            var check = Step("routine.crc.driver", 2);
            check.Extend = ["0xFF", "0x01", "${driver.crc:u16be}"];
            var boot = new BootConfig { Flow = [download, check] };
            var issues = new BootFlowValidator(Workspace).ValidateAppFlow(boot, Current, out var registries);
            Assert.DoesNotContain(issues, issue => issue.Kind == FlashFlowIssueKind.Error);
            var firmware = new FirmwareSet
            {
                Driver = new() { Kind = FirmwareImageKind.Driver, Blocks = [new(0x1000, "123456789"u8.ToArray())] }
            };
            await using var service = new FlashSessionService();
            var frames = new List<CanFrame>();
            service.FrameSent += (_, frame) => frames.Add(frame);
            await service.ConnectAsync(new() { DeviceType = "Mock" });
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var result = await service.FlashAsync(new FlashExecutionRequest(boot, firmware), new(), registries.Security,
                registries.Crc, progress: null, timeout.Token);
            Assert.True(result.Success, result.UserMessage);
            Assert.Contains(result.LogMessages, message => message.Contains("CRC=0x29B1"));
            Assert.Contains(frames, frame => frame.Data is [6, 0x31, 1, 0xFF, 1, 0x29, 0xB1, ..]);
        });
    }

    private AlgorithmEditorViewModel AddCrc(string name)
    {
        Page.AddCommand.Execute(null);
        var editor = Assert.IsType<AlgorithmEditorViewModel>(Page.Editor);
        editor.TypeIndex = 1;
        editor.Name = name;
        return editor;
    }

    private AlgorithmItemViewModel Find(string name) => Assert.Single(Page.Rows, item => item.Name == name);

    private static FlashStepConfig Step(string template, int id) =>
        BuiltInFlowStepTemplateCatalog.FindById(template)!.CreateStep(id);

    private async Task WaitForChecks()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!Page.Ready || Page.RecheckCommand.IsRunning)
        {
            await Task.Delay(10, timeout.Token);
        }
    }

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
