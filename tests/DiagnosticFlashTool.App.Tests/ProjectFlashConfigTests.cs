using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Infrastructure.Configuration;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

public sealed class ProjectFlashConfigTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("DiagnosticFlashTool.FlashConfig-").FullName;
    private readonly MainViewModel _main;
    private UnsavedChangesChoice _choice = UnsavedChangesChoice.Cancel;
    private WorkspaceViewModel Workspace => _main.Workspace;
    private ProjectFlashConfigViewModel Page => _main.ProjectFlashConfig;
    private ProjectConfigEntry Active => Workspace.SelectedProject!;
    private string ProjectFile => Workspace.ProjectConfigPath;

    public ProjectFlashConfigTests()
    {
        var previous = AppConfigurationPaths.TestRootDirectory;
        AppConfigurationPaths.TestRootDirectory = _root;
        try
        {
            var paths = new AppConfigurationPaths();
            File.WriteAllText(paths.SettingsFilePath, """
                {"UserRole":"系统管理员","SelectedDeviceType":"Mock","LogFileEnabled":false}
                """);
            new JsonBootConfigRepository(paths).Save("test.json", new BootConfig
            {
                Name = "台架",
                Flow = [BuiltInFlowStepTemplateCatalog.FindById("download.driver")!.CreateStep(1)]
            });
            File.WriteAllText(paths.ProjectConfigPath, """
                [
                  {
                    "ProjectName":"A", "BootConfigFile":"test.json", "CanProtocol":"CAN FD", "BaudRate":"125K",
                    "PhysicalRequestId":"1792", "FunctionalRequestId":"0x7DF", "ResponseAddressId":"0x708",
                    "DriveFilePath":"original.bin","FlashFilePath":"app.bin",
                    "seedKeyDll":{"AlgorithmName":"First","DllPath":"old.dll","VendorOption":"keep"},
                    "AdditionalSeedKeyDlls":[{"AlgorithmName":"Second","DllPath":"other.dll"}],
                    "CrcAlgorithms":[{"AlgorithmName":"Custom"}], "Extra":{"keep":true}
                  },
                  {"ProjectName":"B","BootConfigFile":"test.json","Custom":123}
                ]
                """);
            _main = new MainViewModel((_, _) => _choice);
        }
        finally
        {
            AppConfigurationPaths.TestRootDirectory = previous;
        }
        Dispatch(() => _main.InitializeAsync());
        Assert.True(Open(0));
    }

    private bool Open(int index) =>
        _main.NavigateToProjectPage(Workspace.Projects[index], (int)ShellPage.ProjectFlashConfig);

    [Fact]
    public void ProjectNavigation_FilterOnlyChangesVisibleGroupsAfterNotification()
    {
        var groups = _main.ProjectNavigationItems;
        var view = _main.ProjectNavigationView;
        var active = groups[0];
        var visibleAtNotification = 0;
        _main.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.ProjectNavigationFilter))
            {
                visibleAtNotification = view.Cast<ProjectNavigationGroupViewModel>().Count();
            }
        };

        _main.ProjectNavigationFilter = "  b  ";
        Assert.Equal(2, visibleAtNotification);
        Assert.Same(groups[1], Assert.Single(view.Cast<ProjectNavigationGroupViewModel>()));
        Assert.Same(active.Project, Active);
        Assert.True(active.IsExpanded);
        Assert.Equal(ShellPage.ProjectFlashConfig, Assert.Single(active.Pages, page => page.IsSelected).Page);

        _main.ProjectNavigationFilter = "missing";
        Assert.Empty(view);
        _main.ProjectNavigationFilter = "  ";
        Assert.Null(view.Filter);
        Assert.Equal(groups, view.Cast<ProjectNavigationGroupViewModel>());
    }

    [Fact]
    public void ProjectNavigation_MoveAndRemoveKeepExistingGroupsAndSelection()
    {
        var groups = _main.ProjectNavigationItems;
        var first = groups[0];
        var second = groups[1];
        Workspace.Projects.Move(1, 0);
        Assert.Same(second, groups[0]);
        Assert.Same(first, groups[1]);
        Assert.True(first.IsExpanded);
        Assert.Equal(ShellPage.ProjectFlashConfig, Assert.Single(first.Pages, page => page.IsSelected).Page);

        Assert.True(Open(0));
        Assert.True(second.IsExpanded);
        Assert.DoesNotContain(first.Pages, page => page.IsSelected);
        Workspace.Projects.RemoveAt(1);
        Assert.Same(second, Assert.Single(groups));
        Assert.Equal(ShellPage.ProjectFlashConfig, Assert.Single(second.Pages, page => page.IsSelected).Page);
    }

    [Fact]
    public void ProjectNavigation_SaveReplacesOnlyTheEditedGroupAndUpdatesItsCommands()
    {
        var original = _main.ProjectNavigationItems[0];
        var other = _main.ProjectNavigationItems[1];
        _main.ProjectNavigationFilter = "a";
        Page.P2ClientMs = "1800";
        Page.SaveCommand.Execute(null);
        Assert.False(Page.HasChanges, Page.StatusText);

        var current = Assert.Single(_main.ProjectNavigationView.Cast<ProjectNavigationGroupViewModel>());
        Assert.NotSame(original, current);
        Assert.Same(Active, current.Project);
        Assert.Same(other, _main.ProjectNavigationItems[1]);
        Assert.True(current.IsExpanded);
        Assert.Equal(ShellPage.ProjectFlashConfig, Assert.Single(current.Pages, page => page.IsSelected).Page);
        current.OpenCommand.Execute(null);
        Assert.Same(current.Project, Active);
        Assert.Equal(ShellPage.ProjectFirmwareFlash, Assert.Single(current.Pages, page => page.IsSelected).Page);
    }

    [Fact]
    public void Navigation_PreservesPermissionsAndDisablesEditingDuringOperation()
    {
        Assert.Equal(["固件刷写", "刷写配置"], _main.ProjectNavigationItems[0].Pages.Select(p => p.Title));
        Assert.True(Page.CanEdit);
        Workspace.IsConnected = true;
        Assert.False(Page.CanEditBus);
        Workspace.IsConnected = false;
        Workspace.IsBusy = true;
        Assert.False(Page.CanEdit);
        Assert.False(Page.DriverSignature.BrowseCommand.CanExecute(null));
        Workspace.IsBusy = false;
        Workspace.SelectedUserRole = "普通用户";
        Assert.True(Open(0));
        Assert.False(Page.CanEdit);
        Assert.False(Page.SeedKeyDll.BrowseCommand.CanExecute(null));
        Assert.False(Page.SaveCommand.CanExecute(null));
        Page.ReturnToFirmwareFlashCommand.Execute(null);
        Assert.Equal(ShellPage.ProjectFirmwareFlash, _main.SelectedShellPage);
    }

    [Fact]
    public void Save_UsesHexAddressesAndProjectTimingWithoutRewritingBootOrAlgorithmData()
    {
        var boot = File.ReadAllBytes(Workspace.FlowConfigFilePath);
        var before = JsonNode.Parse(File.ReadAllText(ProjectFile))!;
        Assert.Equal("CANFD", Page.CanProtocol);
        Assert.Contains("125K", Page.AvailableBaudRates);
        Assert.Equal("700", Page.PhysicalRequestHex);
        Assert.Equal("标准帧（11 位）", Page.FrameFormatText);
        Assert.Equal("1000", Page.P2ClientMs);
        Assert.Equal("6000", Page.P2StarClientMs);
        Assert.Equal("0", Page.S3ClientMs);
        Page.ResponseAddressHex = "0x1fffffff";
        Assert.Equal("扩展帧（29 位）", Page.FrameFormatText);
        Page.P2ClientMs = "1250";
        Page.P2StarClientMs = "6400";
        Page.S3ClientMs = "2500";
        Page.BaudRate = "500K";
        Page.SaveCommand.Execute(null);
        Assert.False(Page.HasChanges, Page.StatusText);
        var saved = Workspace.ProjectRepository.LoadAll()[0];
        Assert.Equal("1792", saved.PhysicalRequestId);
        Assert.Equal("0x1FFFFFFF", Active.ResponseAddressId);
        Assert.Equal("500K", saved.BaudRate);
        var timing = saved.CreateFlashTiming().Validate();
        Assert.Equal(1250, timing.P2ClientMs);
        Assert.Equal(6400, timing.P2StarClientMs);
        Assert.Equal(2500, timing.TesterPresentIntervalMs);
        Assert.Equal(120000, timing.PendingOverallTimeoutMs);
        Assert.Equal(boot, File.ReadAllBytes(Workspace.FlowConfigFilePath));
        var after = JsonNode.Parse(File.ReadAllText(ProjectFile))!;
        foreach (var field in new[] { "seedKeyDll", "AdditionalSeedKeyDlls", "CrcAlgorithms", "Extra", "CanProtocol" })
        {
            Assert.True(JsonNode.DeepEquals(before[0]![field], after[0]![field]), field);
        }
        Assert.True(JsonNode.DeepEquals(before[1], after[1]));
    }

    [Fact]
    public void InvalidInputAndExternalConflict_DoNotPublishDraft()
    {
        var initial = File.ReadAllText(ProjectFile);
        var project = Active;
        Page.PhysicalRequestHex = "20000000";
        Page.SaveCommand.Execute(null);
        Assert.Contains("CAN ID", Page.StatusText);
        Page.PhysicalRequestHex = "701";
        Page.P2StarClientMs = "0";
        Page.SaveCommand.Execute(null);
        Assert.Contains("P2", Page.StatusText);
        Page.P2StarClientMs = "6000";
        Page.S3ClientMs = "5000";
        Page.SaveCommand.Execute(null);
        Assert.Contains("S3", Page.StatusText);
        Assert.Equal(initial, File.ReadAllText(ProjectFile));
        Page.S3ClientMs = "0";
        var external = initial.Replace("125K", "250K");
        File.WriteAllText(ProjectFile, external);
        Page.SaveCommand.Execute(null);
        Assert.Contains("重新加载", Page.StatusText);
        Assert.Same(project, Active);
        Assert.True(Page.HasChanges);
        Assert.Equal(external, File.ReadAllText(ProjectFile));
    }

    [Fact]
    public void Navigation_RespectsCancelDiscardAndSaveWhenProjectIsReplaced()
    {
        Page.P2ClientMs = "1800";
        Assert.False(Open(1));
        Assert.Equal("1800", Page.P2ClientMs);
        _choice = UnsavedChangesChoice.Discard;
        Assert.True(Open(1));
        Assert.Equal("B", Active.ProjectName);
        Assert.False(Page.HasChanges);
        Assert.Equal("1000", Page.P2ClientMs);
        _choice = UnsavedChangesChoice.Save;
        Page.P2ClientMs = "1700";
        Page.ReturnToFirmwareFlashCommand.Execute(null);
        Assert.Equal(ShellPage.ProjectFirmwareFlash, _main.SelectedShellPage);
        Assert.Same(Workspace.Projects[1], Active);
        Assert.Equal(1700, Active.P2ClientMs);
        Assert.Null(Workspace.Projects[0].P2ClientMs);
    }

    [Fact]
    public void SavingConfiguration_LeavesDefaultAndTemporaryFirmwareAlone()
    {
        var temporary = Path.Combine(_root, "temporary.bin");
        File.WriteAllBytes(temporary, [1, 2]);
        Page.ReturnToFirmwareFlashCommand.Execute(null);
        var session = _main.ProjectFirmwareFlash.Session;
        session.DriverFilePath = temporary;
        Assert.True(Open(0));
        Assert.False(Page.HasChanges);
        Page.P2ClientMs = "1234";
        Page.CancelCommand.Execute(null);
        Assert.Equal(temporary, session.DriverFilePath);
        Page.P2ClientMs = "1800";
        Page.SaveCommand.Execute(null);
        Assert.False(Page.HasChanges, Page.StatusText);
        Assert.Equal(temporary, session.DriverFilePath);
        Assert.Equal("original.bin", Workspace.ProjectRepository.LoadAll()[0].DriveFilePath);
        Assert.Equal("app.bin", Workspace.ProjectRepository.LoadAll()[0].FlashFilePath);
        Assert.Null(Active.TesterPresentIntervalMs);
        Assert.Equal(0, Active.CreateFlashTiming().TesterPresentIntervalMs);
        Assert.True(Open(1));
        Assert.Empty(session.DriverFilePath);
    }

    [Fact]
    public void PreflightErrors_BlockFlashingAndAreAvailableOnTheFirmwarePage()
    {
        var session = _main.ProjectFirmwareFlash.Session;
        Active.PhysicalRequestId = "0x20000000";
        Workspace.ReloadSelectedFlow();
        Page.ReturnToFirmwareFlashCommand.Execute(null);
        Assert.True(session.HasProjectFlashConfigurationError);
        Assert.False(session.StartFlashCommand.CanExecute(null));
        Assert.DoesNotContain("刷写配置", session.ProjectFlashStartHint);
        Assert.Contains("CAN ID", session.ProjectFlashDetailToolTip);
    }

    [Fact]
    public void SignatureAndDllPaths_SurviveProjectFormAndPreserveAdditionalAlgorithms()
    {
        var signature = Path.Combine(_root, "driver.sig");
        File.WriteAllBytes(signature, [1, 2, 3]);
        Page.DriverSignature.FilePath = signature;
        Page.ApplicationSignature.FilePath = signature;
        Page.SeedKeyDll.FilePath = Path.Combine(Environment.SystemDirectory, "version.dll");
        Page.P2ClientMs = "1900";
        Page.SaveCommand.Execute(null);
        Assert.False(Page.HasChanges, Page.StatusText);
        var json = JsonNode.Parse(File.ReadAllText(ProjectFile))![0]!.AsObject();
        var first = json.First(p => p.Key.Equals("SeedKeyDll", StringComparison.OrdinalIgnoreCase)).Value!;
        Assert.Equal("keep", first["VendorOption"]!.GetValue<string>());
        Assert.Equal("First", Active.SeedKeyDll!.AlgorithmName);
        Assert.Equal("version.dll", Path.GetFileName(Active.SeedKeyDll.DllPath));
        Assert.Equal("Second", Active.AdditionalSeedKeyDlls!.Single().AlgorithmName);
        Assert.Equal("Custom", Active.CrcAlgorithms!.Single().AlgorithmName);

        _main.SelectedShellPage = ShellPage.ProjectConfig;
        _main.ProjectConfig.EditProjectCommand.Execute(null);
        _main.ProjectConfig.ProjectEditor.ProjectName = "更新后的项目";
        _main.ProjectConfig.SaveProjectEditorCommand.Execute(null);
        var saved = Workspace.ProjectRepository.LoadAll()[0];
        Assert.Equal("更新后的项目", saved.ProjectName);
        Assert.Equal(1900, saved.P2ClientMs);
        Assert.Equal(signature, saved.DriverSignaturePath);
        Assert.Equal(signature, saved.ApplicationSignaturePath);
        Assert.True(Open(0));
        Page.DriverSignature.RemoveCommand.Execute(null);
        Page.SaveCommand.Execute(null);
        Assert.Null(Workspace.ProjectRepository.LoadAll()[0].DriverSignaturePath);
        Assert.True(File.Exists(signature));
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
