using System.IO;
using System.Text;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Application;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Infrastructure.Can;
using DiagnosticFlashTool.Infrastructure.Configuration;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

public sealed class DeveloperOptionsTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("DiagnosticFlashTool.Developer-").FullName;
    private readonly MainViewModel _main;
    private DeveloperOptionsViewModel Page => _main.DeveloperOptions;
    private WorkspaceViewModel Workspace => _main.Workspace;
    private FlashSessionViewModel Session => Page.Session;
    private FlashDiagnosticsViewModel Uds => Session.FlashDiagnostics;
    private string CsvPath => Path.Combine(_directory, "records.csv");
    private static readonly DateTimeOffset Start = new(2026, 12, 22, 10, 12, 30, TimeSpan.Zero);

    public DeveloperOptionsTests()
    {
        var previous = AppConfigurationPaths.TestRootDirectory;
        AppConfigurationPaths.TestRootDirectory = _directory;
        try
        {
            var paths = new AppConfigurationPaths();
            File.WriteAllText(paths.SettingsFilePath, """
                {"UserRole":"系统管理员","SelectedDeviceType":"Mock","SelectedCanChannel":"1",
                 "BaudRateSelectionMode":"project","LogFileEnabled":false}
                """);
            var download = BuiltInFlowStepTemplateCatalog.FindById("download.application")!.CreateStep(2);
            download.BlockSize = "0x80";
            new JsonBootConfigRepository(paths).Save("mock.json", new BootConfig
            {
                Name = "离线测试",
                Flow = [BuiltInFlowStepTemplateCatalog.FindById("session.programming")!.CreateStep(1), download]
            });
            new JsonProjectConfigRepository(paths).SaveAll([Project("CAN"), Project("CANFD")]);
            _main = new MainViewModel();
        }
        finally
        {
            AppConfigurationPaths.TestRootDirectory = previous;
        }

        Assert.Equal(_directory, Workspace.ApplicationDataDirectory);
        RunOnDispatcher(() => _main.InitializeAsync());
        Assert.True(Workspace.IsSystemAdministrator);
        _main.SelectedShellPage = ShellPage.DeveloperOptions;
        Assert.Equal(ShellPage.DeveloperOptions, _main.SelectedShellPage);
        Workspace.SelectedProject = Workspace.Projects.Single(p => p.CanProtocol == "CAN");

        static ProjectConfigEntry Project(string protocol) => new()
        {
            ProjectName = protocol, CanProtocol = protocol, BootConfigFile = "mock.json",
            PhysicalRequestId = "0x700", FunctionalRequestId = "0x7DF", ResponseAddressId = "0x708"
        };
    }

    [Fact]
    public void RoleChange_RestrictsNavigationAndCommandsEvenWithHistory()
    {
        var item = _main.UdsNavigationItems.Single(p => p.Page == ShellPage.DeveloperOptions);
        Assert.True(item.IsVisible);
        Assert.False(Workspace.IsProjectWorkspace);
        Assert.Same(_main.ProjectFirmwareFlash.Session, Session);
        Connect();
        Page.OnFrameReceived(null, new(0x708, [0xAA]));
        Assert.True(Page.SendManualFrameCommand.CanExecute(null));
        AssertHistoryCommands(true);

        Workspace.SelectedUserRole = "普通用户";
        Assert.False(item.IsVisible);
        Assert.False(_main.NavigateToUdsPage(item.PageIndex));
        Assert.NotEqual(ShellPage.DeveloperOptions, _main.SelectedShellPage);
        Assert.False(Page.SendManualFrameCommand.CanExecute(null));
        Assert.False(Page.ToggleFrameCaptureCommand.CanExecute(null));
        AssertHistoryCommands(false);
        Workspace.SelectedUserRole = "系统管理员";
        Assert.True(_main.NavigateToUdsPage(item.PageIndex));
        Assert.True(Page.ToggleFrameCaptureCommand.CanExecute(null));
    }

    [Fact]
    public void AdapterDetection_ClampsChannelsAndResetsSelectionWhenDeviceChanges()
    {
        var channels = Workspace.CanChannels;
        Workspace.SelectedCanChannel = "20";
        var info = new CanDeviceInfo("Mock", "001", 32, true);
        Workspace.ApplyDetectedDeviceInfo(info);
        Assert.Equal(16, channels.Count);
        Assert.Equal("15", Workspace.SelectedCanChannel);
        Workspace.ApplyDetectedDeviceInfo(null);
        Assert.Same(info, Workspace.DetectedCanDeviceInfo);

        List<string?> changes = [];
        Workspace.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        Workspace.SelectedDeviceType = "ZLGCAN";
        Assert.Equal(new[] { "SelectedDeviceType", "DetectedCanDeviceInfo", "DetectedDeviceText",
            "CanFdCapabilityText", "SelectedCanChannel" }, changes);
        Assert.Null(Workspace.DetectedCanDeviceInfo);
        Assert.Equal(new[] { "0", "1" }, channels);
        Assert.Equal("1", Workspace.SelectedCanChannel);
        Assert.Equal("1", new JsonAppSettingsRepository(Workspace.Paths).Load(false).Settings?.SelectedCanChannel);

        Workspace.ApplyDetectedDeviceInfo(info with { ChannelCount = 0 });
        Assert.Equal("0", Assert.Single(channels));
        Assert.Equal("0", Workspace.SelectedCanChannel);
    }

    [Fact]
    public void AdapterBaudRate_NotifiesBeforeSavingAndKeepsCustomRateOutOfAutoSearch()
    {
        var settings = new JsonAppSettingsRepository(Workspace.Paths);
        Assert.Equal(BaudRateSelectionMode.Project, Workspace.GetBaudRateSelectionMode());
        Workspace.SelectedBaudRateMode = "指定波特率";
        Workspace.SelectedBaudRate = "125K";
        Assert.True(Workspace.IsFixedBaudRate);
        Assert.Contains("125K", Workspace.SettingsBaudRates);
        Assert.DoesNotContain("125K", Workspace.BaudRates);

        List<string?> changes = [];
        Workspace.PropertyChanged += (_, args) =>
        {
            changes.Add(args.PropertyName);
            if (args.PropertyName == nameof(Workspace.SettingsBaudRates))
                Assert.Equal("125K", settings.Load(false).Settings?.SelectedBaudRate);
        };
        Workspace.SelectedBaudRateMode = "跟随项目";
        Assert.Equal(new[] { "SelectedBaudRateMode", "IsFixedBaudRate", "SelectedBaudRate", "SettingsBaudRates" }, changes);
        Assert.Equal(Workspace.SelectedProject!.BaudRate, settings.Load(false).Settings?.SelectedBaudRate);
        Workspace.SelectedBaudRateMode = "未知";
        Assert.Equal(BaudRateSelectionMode.Auto, Workspace.GetBaudRateSelectionMode());
        Assert.True(settings.Load(false).Settings?.AutoSearchBaudRate);
    }

    [Fact]
    public void StatusBar_DeviceFollowsMockConnectionChannelAndBaudRate()
    {
        List<string> updates = [];
        _main.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.StatusBarDeviceText))
                updates.Add(_main.StatusBarDeviceText);
        };

        Assert.Equal("设备：未连接", _main.StatusBarDeviceText);
        Connect();
        Assert.Equal("设备：Mock CAN/CANFD / CAN / 500K / 通道 1", updates.Last());
        updates.Clear();
        Workspace.SelectedCanChannel = "0";
        Assert.Equal("设备：Mock CAN/CANFD / CAN / 500K / 通道 0", Assert.Single(updates));

        updates.Clear();
        Workspace.SelectedBaudRate = "250K";
        // 会话先通知设备和协议，工作区再通知波特率，三次刷新都读取新值。
        Assert.Equal(Enumerable.Repeat("设备：Mock CAN/CANFD / CAN / 250K / 通道 0", 3), updates);
        Execute(Session.ToggleConnectionCommand);
        Assert.Equal("设备：未连接", updates.Last());
    }

    [Fact]
    public void StatusBar_ProjectFollowsNavigationAndBootSelection()
    {
        List<string> updates = [];
        _main.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.StatusBarProjectText))
                updates.Add(_main.StatusBarProjectText);
        };

        Assert.Equal("工具与设置 / 项目：CAN / BOOT：mock.json", _main.StatusBarProjectText);
        _main.SelectedShellPage = ShellPage.ProjectFirmwareFlash;
        Assert.Equal("项目：CAN / BOOT：mock.json", Assert.Single(updates));

        updates.Clear();
        Workspace.SelectedProject = null;
        // 清空 BOOT 文件和提交导航各刷新一次，此时都应读取新的项目上下文。
        Assert.Equal(new[] { "项目：未选择", "项目：未选择" }, updates);
        var project = Workspace.Projects.Single(p => p.CanProtocol == "CANFD");
        project.BootConfigFile = string.Empty;
        Workspace.SelectedProject = project;
        Assert.Equal("项目：CANFD", updates.Last());
    }

    [Fact]
    public void StatusBar_LoadingAndClosingTakePriorityAndSettingsRefreshNavigationFirst()
    {
        var previous = AppConfigurationPaths.TestRootDirectory;
        AppConfigurationPaths.TestRootDirectory = _directory;
        MainViewModel main;
        try
        {
            main = new MainViewModel();
        }
        finally
        {
            AppConfigurationPaths.TestRootDirectory = previous;
        }

        List<string?> changes = [];
        List<string> states = [];
        main.PropertyChanged += (_, args) =>
        {
            changes.Add(args.PropertyName);
            if (args.PropertyName == nameof(MainViewModel.StatusBarStateText))
                states.Add(main.StatusBarStateText);
        };
        RunOnDispatcher(async () =>
        {
            await using (main)
            {
                main.ProjectFirmwareFlash.Session.Progress = 100;
                Assert.Equal("状态：正在加载配置", Assert.Single(states));
                await main.InitializeAsync();
                var navigation = changes.IndexOf(nameof(MainViewModel.VisibleToolCount));
                Assert.True(navigation >= 0);
                Assert.Equal(nameof(MainViewModel.StatusBarDeviceText), changes[navigation + 1]);
                Assert.Equal("状态：未开始", states.Last());
                main.ProjectFirmwareFlash.Session.Progress = 100;
                Assert.Equal("状态：已完成", states.Last());
            }
        });
        Assert.Equal("状态：正在退出", states.Last());
    }

    [Fact]
    public void Connection_RequiresIdleWorkspaceAndDisconnectDisablesSend()
    {
        Assert.False(Page.SendManualFrameCommand.CanExecute(null));
        Connect();
        Assert.True(Page.SendManualFrameCommand.CanExecute(null));
        Workspace.IsBusy = true;
        Assert.False(Page.SendManualFrameCommand.CanExecute(null));
        Page.SendManualFrameCommand.Execute(null);
        Assert.Empty(Page.Frames);
        Assert.False(Session.ToggleConnectionCommand.CanExecute(null));
        Workspace.IsBusy = false;
        Execute(Session.ToggleConnectionCommand);
        Assert.False(Workspace.IsConnected);
        Assert.Null(Session.ConnectedProtocol);
        Assert.False(Page.SendManualFrameCommand.CanExecute(null));
    }

    [Fact]
    public void Connection_CloseFailurePublishesDisconnectedAndKeepsDeviceError()
    {
        var factory = new CanDeviceFactory { CreateMock = () => new FailingCanDevice() };
        var service = new FlashSessionService(factory);
        var session = new FlashSessionViewModel(Workspace, new BootFlowValidator(Workspace), service);
        Execute(session.ToggleConnectionCommand);
        Assert.True(Workspace.IsConnected);

        Execute(session.ToggleConnectionCommand);

        Assert.False(service.IsConnected);
        Assert.False(Workspace.IsConnected);
        Assert.False(Workspace.IsBusy);
        Assert.Null(session.ConnectedProtocol);
        Assert.Equal("连接设备", session.ConnectionActionText);
        Assert.False(Page.SendManualFrameCommand.CanExecute(null));
        Assert.Equal(DiagnosticStatusKind.Error, Workspace.StatusKind);
        Assert.Contains("模拟关闭失败", Page.Log.LogEntries.Last().Message);
        RunOnDispatcher(() => session.DisposeAsync().AsTask());
    }

    [Fact]
    public void Connection_CancelWhileWaitingForGateKeepsActiveConnection()
    {
        RunOnDispatcher(async () =>
        {
            var service = new FlashSessionService();
            await using var session = new FlashSessionViewModel(Workspace, new BootFlowValidator(Workspace), service);
            session.ToggleConnectionCommand.Execute(null);
            await WaitUntilAsync(() => !session.ToggleConnectionCommand.IsRunning);
            Assert.True(Workspace.IsConnected);
            using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var traffic = service.WaitForBusTrafficAsync(TimeSpan.FromSeconds(15), wait.Token);

            session.ToggleConnectionCommand.Execute(null);
            Assert.True(Workspace.IsBusy);
            await session.ToggleConnectionCommand.CancelAndWaitAsync();

            Assert.True(service.IsConnected);
            Assert.True(Workspace.IsConnected);
            Assert.False(Workspace.IsBusy);
            Assert.Equal("断开设备", session.ConnectionActionText);
            wait.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => traffic);
        });
    }

    private sealed class FailingCanDevice : ICanDevice
    {
        public event EventHandler<CanFrame>? FrameReceived { add { } remove { } }
        public event EventHandler<CanFrame>? FrameSent { add { } remove { } }
        public bool IsOpen { get; private set; }

        public Task OpenAsync(CanDeviceOptions options, CancellationToken cancellationToken)
        {
            IsOpen = true;
            return Task.CompletedTask;
        }

        public Task CloseAsync(CancellationToken cancellationToken) => throw new IOException("模拟关闭失败");
        public Task SendAsync(CanFrame frame, CancellationToken cancellationToken) => throw new IOException("模拟发送失败");

        public ValueTask DisposeAsync()
        {
            IsOpen = false;
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public void Send_CancelWhileWaitingForGateDoesNotReportFailure()
    {
        RunOnDispatcher(async () =>
        {
            var service = new FlashSessionService();
            await using var session = new FlashSessionViewModel(Workspace, new BootFlowValidator(Workspace), service);
            var page = new DeveloperOptionsViewModel(Workspace, session);
            session.ToggleConnectionCommand.Execute(null);
            await WaitUntilAsync(() => !session.ToggleConnectionCommand.IsRunning);
            Assert.True(Workspace.IsConnected);
            var status = Workspace.StatusText;
            using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var traffic = service.WaitForBusTrafficAsync(TimeSpan.FromSeconds(15), wait.Token);

            page.SendManualFrameCommand.Execute(null);
            Assert.True(page.SendManualFrameCommand.IsRunning);
            await page.SendManualFrameCommand.CancelAndWaitAsync();
            wait.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => traffic);

            Assert.Equal(status, Workspace.StatusText);
            Assert.Empty(page.Frames);
            Assert.DoesNotContain(page.Log.LogEntries, entry => entry.Message.StartsWith("Manual TX"));
            Assert.True(page.SendManualFrameCommand.CanExecute(null));
        });
    }

    [Fact]
    public void Send_DeviceFailureStillReportsError()
    {
        var factory = new CanDeviceFactory { CreateMock = () => new FailingCanDevice() };
        var session = new FlashSessionViewModel(Workspace, new BootFlowValidator(Workspace), new FlashSessionService(factory));
        var page = new DeveloperOptionsViewModel(Workspace, session);
        Execute(session.ToggleConnectionCommand);

        Execute(page.SendManualFrameCommand);

        Assert.Equal(DiagnosticStatusKind.Error, Workspace.StatusKind);
        Assert.Contains("模拟发送失败", Workspace.StatusText);
        Assert.Contains("Manual TX failed", page.Log.LogEntries.Last().Message);
        Execute(session.ToggleConnectionCommand);
        RunOnDispatcher(() => session.DisposeAsync().AsTask());
    }

    [Fact]
    public void Send_StaleConnectionFlagCannotProduceFalseSuccess()
    {
        // 单独模拟连接标记尚未更新的窗口，真实会话没有活动协议。
        Workspace.IsConnected = true;
        var status = Workspace.StatusText;
        Execute(Page.SendManualFrameCommand);
        Assert.Empty(Page.Frames);
        Assert.Equal(status, Workspace.StatusText);
        Assert.DoesNotContain(Page.Log.LogEntries, e => e.Message.StartsWith("Manual TX"));
    }

    [Fact]
    public void Firmware_SelectionShowsRequiredAndInvalidFilesUntilValid()
    {
        Connect();
        var missing = Assert.Single(Session.ProjectFirmwareFiles);
        Assert.Equal(DiagnosticStatusKind.Warning, missing.StatusKind);
        Assert.Equal("必选", missing.StatusText);
        Assert.Equal("请选择固件文件。", missing.StatusDetail);
        Assert.False(Session.StartFlashCommand.CanExecute(null));

        var path = Path.Combine(_directory, "empty.bin");
        CheckInvalid("文件不存在，请重新选择。");
        File.WriteAllBytes(path, []);
        CheckInvalid("文件没有可刷写的数据。");

        PrepareFirmware(4);
        var valid = Assert.Single(Session.ProjectFirmwareFiles);
        Assert.Equal(DiagnosticStatusKind.Success, valid.StatusKind);
        Assert.Equal("已校验", valid.StatusText);
        Assert.Equal("0x00000000 · 4 字节", valid.ImageSummary);

        void CheckInvalid(string expectedDetail)
        {
            RunOnDispatcher(async () =>
            {
                Session.ApplicationFilePath = path;
                await WaitUntilAsync(() => Session.ProjectFirmwareFiles.All(f => f.StatusKind != DiagnosticStatusKind.Running));
            });
            var file = Assert.Single(Session.ProjectFirmwareFiles);
            Assert.Equal(DiagnosticStatusKind.Error, file.StatusKind);
            Assert.Equal("文件无效", file.StatusText);
            Assert.Equal(expectedDetail, file.StatusDetail);
            Assert.Empty(file.ImageSummary);
            Assert.False(Session.StartFlashCommand.CanExecute(null));
        }
    }

    [Fact]
    public void Firmware_EmptyFileAfterPreviewStopsFlashingBeforeAnyRequest()
    {
        Connect();
        PrepareFirmware(4);
        File.WriteAllBytes(Session.ApplicationFilePath, []);
        Execute(Session.StartFlashCommand);

        var file = Assert.Single(Session.ProjectFirmwareFiles);
        Assert.Equal(DiagnosticStatusKind.Error, file.StatusKind);
        Assert.Equal("文件没有可刷写的数据。", file.StatusDetail);
        Assert.Equal(DiagnosticStatusKind.Error, Session.DownloadStatusKind);
        Assert.False(Session.StartFlashCommand.CanExecute(null));
        Assert.Empty(Page.Frames);
        Assert.Empty(Uds.Communications);
    }

    [Fact]
    public void Flash_UsesSharedSessionResetsOldHistoryAndCapturesTraffic()
    {
        Connect();
        Assert.False(Session.StartFlashCommand.CanExecute(null));
        PrepareFirmware(4);
        Uds.AddCommunication(new(null, Start, true, new byte[] { 0xEE }));
        Execute(Session.StartFlashCommand);

        Assert.Equal(DiagnosticStatusKind.Success, _main.ProjectFirmwareFlash.Session.DownloadStatusKind);
        Assert.Equal(100, Session.Progress);
        Assert.Equal("状态：已完成", _main.StatusBarStateText);
        Assert.Same(Session.ProjectFlowSteps[^1], Session.LastProjectFlashStep);
        Assert.All(Session.ProjectFlowSteps, step => Assert.Equal(DiagnosticStatusKind.Success, step.StatusKind));
        Assert.Equal("1 / 1", Session.ProjectFlashPackageProgressText);
        Assert.Equal(2, Uds.Nodes.Count);
        Assert.All(Uds.Nodes, node =>
        {
            Assert.Equal(DiagnosticStatusKind.Success, node.StatusKind);
            Assert.Equal("完成", node.StatusText);
        });
        Assert.DoesNotContain(Uds.Communications, row => row.FullDataText == "EE");
        Assert.Contains(Uds.Nodes[1].Communications, row => row.FullDataText == "36 01 00 01 02 03");
        Assert.Contains(Uds.Nodes[1].Communications, row => row.FullDataText == "76 01" && row.Direction == "RX");
        Assert.Contains(Page.Frames, row => row.Direction == "TX" && row.Id == 0x700);
        Assert.Contains(Page.Frames, row => row.Direction == "RX" && row.Id == 0x708);
        Assert.True(Page.SendManualFrameCommand.CanExecute(null));
    }

    [Fact]
    public void Flash_CancelDuringTransferBlocksReentryAndRestoresSession()
    {
        Connect();
        PrepareFirmware(32768);
        RunOnDispatcher(async () =>
        {
            Session.StartFlashCommand.Execute(null);
            await WaitUntilAsync(() => Uds.Communications.Any(row => row.IsLongTransferData));
            Assert.False(Session.StartFlashCommand.CanExecute(null));
            Assert.False(Page.SendManualFrameCommand.CanExecute(null));
            var project = Workspace.SelectedProject;
            Workspace.SelectedProject = Workspace.Projects.Single(p => p != project);
            Assert.Same(project, Workspace.SelectedProject);
            Assert.True(Session.CancelFlashCommand.CanExecute(null));
            Assert.Equal("状态：下载中", _main.StatusBarStateText);
            Session.CancelFlashCommand.Execute(null);
            await WaitUntilAsync(() => !Session.StartFlashCommand.IsRunning);
        });
        Assert.Equal(DiagnosticStatusKind.Warning, Session.DownloadStatusKind);
        Assert.Equal("状态：已取消", _main.StatusBarStateText);
        Assert.True(Session.Progress < 100);
        Assert.Contains(Uds.Communications, row => row.Direction == "TX" && row.FullDataText == "37");
        Assert.Contains(Uds.Communications, row => row.Direction == "TX" && row.FullDataText == "10 01");
        Assert.False(Session.CancelFlashCommand.CanExecute(null));
        Assert.True(Page.SendManualFrameCommand.CanExecute(null));
    }

    [Fact]
    public void Flash_ChangedFlowFailsPreflightWithoutSending()
    {
        Connect();
        PrepareFirmware(4);
        Workspace.BootRepository.Save("mock.json", new BootConfig { Name = "变更", Flow = [] });
        Execute(Session.StartFlashCommand);
        Assert.Equal(DiagnosticStatusKind.Error, Session.DownloadStatusKind);
        Assert.Equal("状态：刷写失败", _main.StatusBarStateText);
        Assert.Contains("流程文件已更新", Workspace.StatusText);
        Assert.Empty(Page.Frames);
        Assert.Empty(Uds.Communications);
    }

    [Fact]
    public void Protocol_FollowsProjectThenConnectionUntilExplicitSelection()
    {
        Assert.Equal("CAN", Page.ManualFrameCanProtocol);
        Workspace.SelectedProject = Workspace.Projects.Single(p => p.CanProtocol == "CANFD");
        Assert.Equal("CANFD", Page.ManualFrameCanProtocol);
        Connect();
        Workspace.SelectedProject = Workspace.Projects.Single(p => p.CanProtocol == "CAN");
        Assert.Equal("CANFD", Page.ManualFrameCanProtocol);
        Page.ManualFrameCanProtocol = "CAN";
        Assert.Equal("CAN", Page.ManualFrameCanProtocol);
        Execute(Session.ToggleConnectionCommand);
        Workspace.SelectedProject = Workspace.Projects.Single(p => p.CanProtocol == "CANFD");
        Assert.Equal("CAN", Page.ManualFrameCanProtocol);
    }

    [Theory]
    [InlineData("CAN", "CAN", "0", 0, 0, "标准帧", "—")]
    [InlineData("CAN", "CAN", " 0X7ff ", 8, 0x7FF, "标准帧", "—")]
    [InlineData("CAN", "CAN", "800", 1, 0x800, "扩展帧", "—")]
    [InlineData("CANFD", "CAN FD", "1FFFFFFF", 64, 0x1FFFFFFF, "扩展帧", "是")]
    [InlineData("CANFD", "CANFD", "7E0", 12, 0x7E0, "标准帧", "否")]
    [InlineData("CANFD", "CAN", "7E0", 8, 0x7E0, "标准帧", "—")]
    public void Send_EmitsOneFrameWithExpectedFlags(string connection, string protocol, string id,
        int length, int expectedId, string format, string brs)
    {
        Workspace.SelectedProject = Workspace.Projects.Single(p => p.CanProtocol == connection);
        Workspace.UseBitRateSwitch = brs != "否";
        Connect();
        Page.ManualFrameCanProtocol = protocol;
        Page.ManualFrameId = id;
        Page.ManualFrameData = string.Join(" ", Enumerable.Repeat("A5", length));
        Execute(Page.SendManualFrameCommand);

        var row = Assert.Single(Page.Frames);
        Assert.Equal("TX", row.Direction);
        Assert.Equal((uint)expectedId, row.Id);
        Assert.Equal(format, row.FormatText);
        Assert.Equal(protocol == "CAN" ? "CAN" : "CAN FD", row.ProtocolText);
        Assert.Equal(brs, row.BrsText);
        Assert.Equal(1u, row.Channel);
        Assert.Equal(length, row.Dlc);
        Assert.Equal(Page.ManualFrameData, row.DataText);
        Assert.Equal(DiagnosticStatusKind.Success, Workspace.StatusKind);
        Assert.Contains(Page.Log.LogEntries, entry => entry.Message.StartsWith("Manual TX:"));
    }

    [Theory]
    [InlineData("CAN", "CAN", 9, "8 字节")]
    [InlineData("CANFD", "CANFD", 65, "64 字节")]
    [InlineData("CAN", "CANFD", 8, "不能发送 CAN FD")]
    [InlineData("CANFD", "CAN", 9, "8 字节")]
    public void Send_RejectsLengthOrProtocolMismatch(string connection, string protocol, int length, string reason)
    {
        Workspace.SelectedProject = Workspace.Projects.Single(p => p.CanProtocol == connection);
        Connect();
        Page.ManualFrameCanProtocol = protocol;
        Page.ManualFrameData = new string('A', length * 2);
        AssertRejected(reason);
    }

    [Theory]
    [InlineData("  ", "CAN ID 不能为空")]
    [InlineData("0x", "CAN ID 不能为空")]
    [InlineData("7XZ", "发送报文失败")]
    [InlineData("20000000", "0x1FFFFFFF")]
    [InlineData("10000000000000000", "ID超出有效范围")]
    public void Send_RejectsInvalidId(string id, string reason)
    {
        Connect();
        Page.ManualFrameId = id;
        AssertRejected(reason);
    }

    [Theory]
    [InlineData("GG")]
    [InlineData("01 100")]
    public void Send_InvalidDataReportsErrorAndNoFrame(string data)
    {
        Connect();
        Page.ManualFrameData = data;
        Assert.Equal("无效数据", Page.ManualFrameByteCountText);
        AssertRejected("发送报文失败");
    }

    [Fact]
    public void ByteCount_NotifiesForChangesAndUnderstandsHexFormats()
    {
        Assert.Equal("3 字节", Page.ManualFrameByteCountText);
        var counts = new List<string>();
        Page.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(Page.ManualFrameByteCountText))
                counts.Add(Page.ManualFrameByteCountText);
        };
        Page.ManualFrameData = "";
        Page.ManualFrameData = "F";
        Page.ManualFrameData = "0xA5,01-02";
        Page.ManualFrameData = "ABCD";
        Page.ManualFrameData = "ABCD";
        Assert.Equal(new[] { "0 字节", "1 字节", "3 字节", "2 字节" }, counts);
    }

    [Theory]
    [InlineData("1", false, "1")]
    [InlineData("60000", true, "60000")]
    [InlineData("2147483647", true, "60000")]
    [InlineData("-2147483648", false, "1")]
    [InlineData("abc", true, "101")]
    [InlineData("100", false, "99")]
    public void Loop_AdjustmentIsGatedAndClamped(string input, bool increase, string expected)
    {
        var command = increase ? Page.IncreaseManualFrameIntervalCommand : Page.DecreaseManualFrameIntervalCommand;
        Assert.Equal("100", Page.ManualFrameIntervalMillisecondsText);
        Assert.False(command.CanExecute(null));
        Page.IsManualFrameLoopEnabled = true;
        Page.ManualFrameIntervalMillisecondsText = input;
        Assert.True(command.CanExecute(null));
        command.Execute(null);
        Assert.Equal(expected, Page.ManualFrameIntervalMillisecondsText);
    }

    [Fact]
    public void Loop_CurrentCommandStillSendsOnce()
    {
        Connect();
        Page.ManualFrameData = "A5";
        Page.ManualFrameIntervalMillisecondsText = "10";
        Page.IsManualFrameLoopEnabled = true;
        Execute(Page.SendManualFrameCommand);
        RunOnDispatcher(() => Task.Delay(100));
        Assert.Equal("TX", Assert.Single(Page.Frames).Direction);
    }

    [Fact]
    public void Can_SearchDistinguishesExactIdFromPartialIdAndData()
    {
        Page.OnFrameReceived(null, new(0x7E0, [0xAA, 0xBB]));
        Page.OnFrameSent(null, new(0x17E0, [0xCC]));
        Page.FrameSearchText = " 7e0 ";
        Assert.Equal(2, Page.Frames.Count);
        Page.FrameSearchText = " 0X7e0 ";
        Assert.Equal(0x7E0u, Assert.Single(Page.Frames).Id);
        Page.FrameSearchText = "0xZZ";
        Assert.Empty(Page.Frames);
        Assert.Contains("调整筛选", Page.EmptyFrameHintText);
        AssertHistoryCommands(true);
        Page.FrameSearchText = "aa bB";
        Assert.Equal("RX", Assert.Single(Page.Frames).Direction);
        Page.SelectedFrameDirectionFilter = "TX";
        Assert.Empty(Page.Frames);
        Page.FrameSearchText = " ";
        Assert.Equal("TX", Assert.Single(Page.Frames).Direction);
    }

    [Fact]
    public void Can_PausedRxRemainsExportableWhileTxStaysVisible()
    {
        Assert.True(Page.IsCanFrameView);
        Assert.Contains("连接设备", Page.EmptyFrameHintText);
        AssertHistoryCommands(false);
        Page.ToggleFrameCaptureCommand.Execute(null);
        Assert.Contains("暂停", Page.EmptyFrameHintText);
        Page.OnFrameReceived(null, new(0x81, [0xAB], 1, false, Timestamp: Start,
            IsCanFd: true, BitRateSwitch: true, ErrorStateIndicator: true));
        Assert.Empty(Page.Frames);
        AssertHistoryCommands(true);
        Page.OnFrameSent(null, new(0x82, [0xCD], Timestamp: Start.AddSeconds(1)));
        Assert.Equal("TX", Assert.Single(Page.Frames).Direction);
        Page.ToggleFrameCaptureCommand.Execute(null);
        Page.OnFrameReceived(null, new(0x83, [0xEF], Timestamp: Start.AddSeconds(2)));
        Page.SelectedFrameDirectionFilter = "RX";
        Page.SelectedFrameTimeDisplayMode = "相对时间";
        var row = Assert.Single(Page.Frames);
        Assert.Equal(0x83u, row.Id);
        Assert.Equal("00:00:01.000", row.TimestampDisplayText);
        var lines = Export();
        Assert.Equal(4, lines.Length);
        Assert.Equal("Time,Direction,Channel,ID,Format,Protocol,BRS,ESI,DLC,Data", lines[0]);
        Assert.Equal($"{Start.LocalDateTime:HH:mm:ss.fff},RX,1,0x00000081,标准帧,CAN FD,是,是,1,AB", lines[1]);
        Assert.Contains(",TX,", lines[2]);
        Assert.StartsWith(row.Timestamp + ",RX,", lines[3]);
        Assert.False(File.ReadAllBytes(CsvPath).AsSpan().StartsWith(Encoding.UTF8.Preamble));
    }

    [Fact]
    public void CommunicationSummary_FollowsTheActiveViewIncludingHiddenAndPausedHistory()
    {
        var summaries = new List<string>();
        Page.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(Page.CommunicationSummaryText))
                summaries.Add(Page.CommunicationSummaryText);
        };

        Assert.Equal("暂无记录", Page.CommunicationSummaryText);
        Page.OnFrameReceived(null, new(0x708, [0xAA]));
        Page.FrameSearchText = "FF";
        Page.ToggleFrameCaptureCommand.Execute(null);
        Assert.Equal("已暂停显示接收帧", Page.FrameCapturePausedText);
        Page.OnFrameReceived(null, new(0x708, [0xFF]));
        Message(null, 0, false, 0x3E, 0x00);
        Assert.Equal(new[] { "可见 1 条", "可见 0 条 · 保留 1 条", "可见 0 条 · 保留 2 条" }, summaries);

        Page.IsUdsCommunicationView = true;
        Assert.Equal("可见 0 条 · 保留 1 条", summaries[^1]);
        Page.ToggleFrameCaptureCommand.Execute(null);
        Assert.Equal("已暂停显示", Page.FrameCapturePausedText);
        Message(null, 10, true, 0xFF);
        Assert.Equal("可见 0 条 · 保留 2 条", summaries[^1]);
        Page.ToggleFrameCaptureCommand.Execute(null);
        Assert.Equal("可见 1 条 · 保留 2 条", summaries[^1]);
        Uds.Reset();
        Assert.Equal("暂无记录", summaries[^1]);
        AssertHistoryCommands(false);

        Page.IsCanFrameView = true;
        Assert.Equal("可见 0 条 · 保留 2 条", summaries[^1]);
        AssertHistoryCommands(true);
        Page.ClearCommunicationHistory();
        Assert.Equal("暂无记录", summaries[^1]);
    }

    [Fact]
    public void Can_EvictsAtSeparateDisplayAndExportLimits()
    {
        for (uint id = 1; id <= 5001; id++)
        {
            Page.OnFrameReceived(null, new(id, [0xAA]));
            if (id == 1000)
                Assert.Equal(1u, Page.Frames[0].Id);
        }

        Assert.Equal(1000, Page.Frames.Count);
        Assert.Equal("可见 1000 条 · 保留 5000 条", Page.CommunicationSummaryText);
        Assert.Equal(4002u, Page.Frames[0].Id);
        Assert.Equal(5001u, Page.Frames[^1].Id);
        Page.FrameSearchText = "0x1";
        Assert.Empty(Page.Frames);
        Assert.Equal("可见 0 条 · 保留 5000 条", Page.CommunicationSummaryText);
        var lines = Export();
        Assert.Equal(5001, lines.Length);
        Assert.Equal(Enumerable.Range(2, 5000).Select(i => $"0x{i:X8}"), lines.Skip(1).Select(l => l.Split(',')[3]));
    }

    [Fact]
    public void Can_RelativeTimeHandlesReorderingLongRunsAndNewOrigin()
    {
        Page.OnFrameReceived(null, new(1, [], Timestamp: Start));
        Page.OnFrameSent(null, new(2, [], Timestamp: Start.AddMilliseconds(-10)));
        Page.SelectedFrameTimeDisplayMode = "相对时间";
        Page.OnFrameSent(null, new(3, [], Timestamp: Start.AddHours(25)));
        Assert.Equal(new[] { "00:00:00.000", "-00:00:00.010", "25:00:00.000" },
            Page.Frames.Select(f => f.TimestampDisplayText));
        Page.ClearCommunicationHistory();
        Page.OnFrameReceived(null, new(4, [], Timestamp: Start.AddHours(28)));
        var current = Assert.Single(Page.Frames);
        Assert.Equal("00:00:00.000", current.TimestampDisplayText);
        Page.SelectedFrameTimeDisplayMode = "绝对时间";
        Assert.Equal(current.Timestamp, current.TimestampDisplayText);
    }

    [Fact]
    public void Views_ShareFiltersButKeepIndependentPauseAndHistoryStates()
    {
        Page.OnFrameReceived(null, new(0x708, [0xAB]));
        Page.SelectedFrameDirectionFilter = "RX";
        Page.FrameSearchText = "ab";
        Page.SelectedFrameTimeDisplayMode = "相对时间";
        Page.IsFrameAutoScrollEnabled = false;
        Page.ToggleFrameCaptureCommand.Execute(null);
        Page.IsUdsCommunicationView = true;
        Assert.False(Page.IsFrameCapturePaused);
        Assert.Equal("刷写 UDS 诊断", Page.CommunicationViewTitle);
        AssertHistoryCommands(false);
        Message(null, 0, false, 0xAB);
        Message(null, 10, true, 0xAA);
        Message(null, 25, true, 0xAB);
        Assert.Equal("00:00:00.025", Assert.Single(Uds.VisibleCommunications).TimeText);
        AssertHistoryCommands(true);
        Page.IsCanFrameView = true;
        Assert.Equal("继续", Page.FrameCaptureActionText);
        Assert.False(Page.IsFrameAutoScrollEnabled);
        Assert.Single(Page.Frames);
        Page.ToggleFrameCaptureCommand.Execute(null);
        Assert.Equal("暂停", Page.FrameCaptureActionText);
    }

    [Fact]
    public void Uds_EmptyHintsDistinguishMissingNodeFilterAndPause()
    {
        Assert.Contains("新接收的 CAN", Page.FrameCaptureHintText);
        Page.IsUdsCommunicationView = true;
        Assert.Contains("记录继续", Page.FrameCaptureHintText);
        Assert.Contains("开始刷写", Uds.EmptyCommunicationText);
        Uds.ReportNode(0, "", false, Start);
        Uds.SelectedNode = Assert.Single(Uds.Nodes);
        Assert.Contains("未命名节点", Uds.SelectedNode.DisplayName);
        Assert.Contains("该节点暂无", Uds.EmptyCommunicationText);
        Message(0, 0, false, 0x3E, 0x00);
        Assert.Contains("调整筛选", Uds.EmptyCommunicationText);
        Page.ToggleFrameCaptureCommand.Execute(null);
        Message(0, 10, true, 0xAA);
        Uds.IsDisplayPaused = true;
        Assert.Contains("显示已暂停", Uds.EmptyCommunicationText);
        Uds.HideTesterPresent = false;
        Assert.Equal("3E 00", Assert.Single(Uds.VisibleCommunications).FullDataText);
        Uds.Reset();
        Assert.Empty(Uds.Nodes);
        Assert.Null(Uds.SelectedNode);
        Assert.Equal("暂无刷写节点", Uds.EmptyLogText);
    }

    [Fact]
    public void Uds_HeartbeatsAndAbnormalOnlyIncludePendingAndTimeout()
    {
        Page.IsUdsCommunicationView = true;
        Message(null, 0, false, 0x3E, 0x00);
        Message(null, 1, true, 0x7E, 0x00);
        Message(null, 2, true, 0x7F, 0x3E, 0x12);
        Timeout(null, 3, 0x3E);
        Assert.Empty(Uds.VisibleCommunications);
        AssertHistoryCommands(true);
        Message(null, 4, true, 0x50, 0x02);
        Message(null, 5, true, 0x7F, 0x31, 0x78);
        Timeout(null, 6, 0x22);
        Assert.Equal("3 条", Uds.VisibleCommunicationCountText);
        Uds.AbnormalCommunicationsOnly = true;
        Assert.Equal(new[] { "7F 31 78", "服务 0x22 通信超时" }, Uds.VisibleCommunications.Select(r => r.DataPreview));
        Uds.HideTesterPresent = false;
        Assert.Equal(4, Uds.VisibleCommunications.Count);
        Page.FrameSearchText = " 0x22 ";
        Assert.Equal("超时", Assert.Single(Uds.VisibleCommunications).Direction);
        Page.SelectedFrameDirectionFilter = "RX";
        Assert.Empty(Uds.VisibleCommunications);
        Page.FrameSearchText = "";
        Assert.Equal(2, Uds.VisibleCommunications.Count);
    }

    [Fact]
    public void Uds_NodeScopeAndPauseResumeUseGlobalHistoryIndexOnce()
    {
        Page.IsUdsCommunicationView = true;
        Uds.ReportNode(0, "A", false, Start);
        Message(0, 0, false, 0x10, 0x02);
        Uds.ReportNode(0, "A", true, Start.AddMilliseconds(20));
        Uds.ReportNode(1, "B", false, Start.AddMilliseconds(20));
        Message(1, 20, true, 0xAA);
        Page.ToggleFrameCaptureCommand.Execute(null);
        Message(1, 30, false, 0xBB);
        Message(1, 45, true, 0xCC);
        Message(null, 50, true, 0xDD);
        Uds.SelectedNode = Uds.Nodes[1];
        Page.SelectedFrameTimeDisplayMode = "相对时间";
        Page.SelectedFrameDirectionFilter = "RX";
        Assert.Equal("AA", Assert.Single(Uds.VisibleCommunications).FullDataText);
        Page.ToggleFrameCaptureCommand.Execute(null);
        Assert.Equal(new[] { "00:00:00.000", "00:00:00.025" }, Uds.VisibleCommunications.Select(r => r.TimeText));
        Uds.ShowAllCommunicationsCommand.Execute(null);
        Assert.False(Uds.ShowAllCommunicationsCommand.CanExecute(null));
        Assert.Equal(3, Uds.VisibleCommunications.Count);
        Assert.Equal("会话收尾", Uds.VisibleCommunications[^1].NodeName);
        Page.FrameSearchText = " b ";
        Assert.Equal(2, Uds.VisibleCommunications.Count);
        Assert.Contains("20 ms", Uds.Nodes[0].TimingText);
        Uds.Finish("通信失败", DiagnosticStatusKind.Error);
        Assert.Equal(DiagnosticStatusKind.Error, Uds.Nodes[1].StatusKind);
        Assert.Equal("通信失败", Uds.Nodes[1].ResultDetail);
    }

    [Fact]
    public void Uds_PreviewThresholdOnlyFoldsLongTransferRequests()
    {
        Page.IsUdsCommunicationView = true;
        var payload = new byte[] { 0x36, 0x03, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 0xFA };
        Message(null, 0, false, payload[..16]);
        Message(null, 1, false, payload);
        Message(null, 2, true, payload);
        var rows = Uds.VisibleCommunications;
        Assert.True(Uds.CollapseLongData);
        Assert.False(rows[0].IsLongTransferData);
        Assert.Equal(rows[0].FullDataText, rows[0].DataPreview);
        Assert.True(rows[1].IsLongTransferData);
        Assert.StartsWith("块 0x03 · 17 字节", rows[1].DataPreview);
        Assert.DoesNotContain("FA", rows[1].DataPreview);
        Assert.False(rows[2].IsLongTransferData);
        Page.FrameSearchText = "fa";
        Assert.Equal(2, rows.Count);
        Uds.CollapseLongData = false;
        Assert.All(rows, row => Assert.EndsWith(" FA", row.FullDataText));
    }

    [Fact]
    public void Clear_PreservesOtherModeRunningNodeAndPausedBoundary()
    {
        Page.OnFrameSent(null, new(1, [0xFF]));
        Page.IsUdsCommunicationView = true;
        Uds.ReportNode(0, "下载", false, Start);
        Uds.SelectedNode = Uds.Nodes[0];
        Session.Progress = 42;
        Message(0, 1, false, 0x34);
        Page.ToggleFrameCaptureCommand.Execute(null);
        Message(0, 2, true, 0x74);
        Page.ClearCommunicationHistory();

        AssertHistoryCommands(false);
        Assert.Empty(Uds.SnapshotHistory());
        Assert.Empty(Uds.SelectedNode.Communications);
        Assert.Empty(Uds.VisibleCommunications);
        Assert.True(Page.IsFrameCapturePaused);
        Assert.Equal(42, Session.Progress);
        Assert.Equal(DiagnosticStatusKind.Running, Uds.SelectedNode.StatusKind);
        Message(0, 3, true, 0x76, 0x01);
        Assert.Empty(Uds.VisibleCommunications);
        Page.ToggleFrameCaptureCommand.Execute(null);
        Uds.ReportNode(0, "下载", true, Start.AddSeconds(1));
        Assert.Equal(DiagnosticStatusKind.Success, Uds.SelectedNode.StatusKind);
        Assert.Equal("76 01", Assert.Single(Uds.VisibleCommunications).FullDataText);
        Page.IsCanFrameView = true;
        Assert.Single(Page.Frames);
        Page.ClearCommunicationHistory();
        AssertHistoryCommands(false);
        Assert.Empty(Page.Frames);
        Assert.Single(Export());
        Assert.Single(Uds.SnapshotHistory());
    }

    [Fact]
    public void Export_UdsIncludesHiddenPausedAndOtherNodesWithQuotedNames()
    {
        Page.IsUdsCommunicationView = true;
        Uds.ReportNode(0, "A,\"应用\"", false, Start);
        Message(0, 0, false, 0x3E, 0x00);
        Uds.ReportNode(0, "A", true, Start);
        Uds.ReportNode(1, "B", false, Start);
        Uds.SelectedNode = Uds.Nodes[0];
        Page.SelectedFrameTimeDisplayMode = "相对时间";
        Page.FrameSearchText = "不匹配";
        Page.ToggleFrameCaptureCommand.Execute(null);
        Message(1, 1, false, 0x36, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16);
        Timeout(null, 2, 0x31);
        Assert.Empty(Uds.VisibleCommunications);

        var lines = Export();
        Assert.True(File.ReadAllBytes(CsvPath).AsSpan().StartsWith(Encoding.UTF8.Preamble));
        var time = Start.LocalDateTime;
        Assert.Equal(new[]
        {
            "Time,Node,Direction,Data",
            $"{time:HH:mm:ss.fff},\"01  A,\"\"应用\"\"\",TX,3E 00",
            $"{time.AddMilliseconds(1):HH:mm:ss.fff},\"02  B\",TX,36 01 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E 0F 10",
            $"{time.AddMilliseconds(2):HH:mm:ss.fff},\"会话收尾\",超时,服务 0x31 通信超时"
        }, lines);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Export_SnapshotSurvivesClearAndCancellationPreservesFile(bool uds)
    {
        Page.IsUdsCommunicationView = uds;
        Page.OnFrameReceived(null, new(1, [0xAB]));
        Message(null, 0, false, 0xCD);
        RunOnDispatcher(async () =>
        {
            var writing = Page.ExportHistoryAsync(CsvPath, CancellationToken.None);
            Page.ClearCommunicationHistory();
            await writing;
            var lines = File.ReadAllLines(CsvPath);
            Assert.Equal(2, lines.Length);
            Assert.EndsWith(uds ? ",CD" : ",AB", lines[1]);
            var saved = File.ReadAllBytes(CsvPath);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                Page.ExportHistoryAsync(CsvPath, new CancellationToken(canceled: true)));
            Assert.Equal(saved, File.ReadAllBytes(CsvPath));
        });
    }

    [Fact]
    public void Export_LockedFileIsUnchangedAndTemporaryFileIsRemoved()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_directory, "export"));
        var path = Path.Combine(folder.FullName, "locked.csv");
        File.WriteAllText(path, "原始记录");
        Page.OnFrameSent(null, new(1, [0xAA]));
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            RunOnDispatcher(async () =>
            {
                // Windows 替换独占文件时可能返回共享冲突或拒绝访问。
                var error = await Record.ExceptionAsync(() => Page.ExportHistoryAsync(path, CancellationToken.None));
                Assert.True(error is IOException or UnauthorizedAccessException, error?.ToString());
            });
        }
        Assert.Equal("原始记录", File.ReadAllText(path));
        Assert.Single(folder.GetFiles());
    }

    private void Message(int? node, int ms, bool response, params byte[] data) =>
        Uds.AddCommunication(new(node, Start.AddMilliseconds(ms), response, data));

    private void Timeout(int? node, int ms, byte service) =>
        Uds.AddCommunication(new(node, Start.AddMilliseconds(ms), false, ReadOnlyMemory<byte>.Empty)
        {
            TimedOutServiceId = service
        });

    private void AssertHistoryCommands(bool enabled)
    {
        Assert.Equal(enabled, Page.ClearFramesCommand.CanExecute(null));
        Assert.Equal(enabled, Page.ExportFramesCommand.CanExecute(null));
    }

    private void AssertRejected(string reason)
    {
        Execute(Page.SendManualFrameCommand);
        Assert.Empty(Page.Frames);
        AssertHistoryCommands(false);
        Assert.Equal(DiagnosticStatusKind.Error, Workspace.StatusKind);
        Assert.Contains(reason, Workspace.StatusText);
        Assert.Contains(Page.Log.LogEntries, entry => entry.Message.StartsWith("Manual TX failed:"));
    }

    private string[] Export()
    {
        RunOnDispatcher(() => Page.ExportHistoryAsync(CsvPath, CancellationToken.None));
        return File.ReadAllLines(CsvPath);
    }

    private void Connect()
    {
        Assert.Equal("Mock", Workspace.SelectedDeviceType);
        Execute(Session.ToggleConnectionCommand);
        Assert.True(Workspace.IsConnected, Workspace.StatusText);
        Assert.Equal(Workspace.SelectedProject!.CanProtocol, Session.ActiveProtocolText);
    }

    private void PrepareFirmware(int size)
    {
        var path = Path.Combine(_directory, "sample.bin");
        File.WriteAllBytes(path, Enumerable.Range(0, size).Select(i => (byte)i).ToArray());
        RunOnDispatcher(async () =>
        {
            Session.ApplicationFilePath = path;
            await WaitUntilAsync(() => Session.ProjectFirmwareFiles.All(f => f.StatusKind != DiagnosticStatusKind.Running));
            Assert.True(Session.StartFlashCommand.CanExecute(null), Session.ProjectFlashStartHint);
        });
    }

    private static void Execute(AsyncRelayCommand command)
    {
        Assert.True(command.CanExecute(null));
        RunOnDispatcher(async () =>
        {
            command.Execute(null);
            await WaitUntilAsync(() => !command.IsRunning);
        });
    }

    private static async Task WaitUntilAsync(Func<bool> done)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!done())
            await Task.Delay(10, timeout.Token);
    }

    // 刷写通过 DispatcherTimer 分批应用状态，等待异步命令时仍须调度这些通知。
    private static void RunOnDispatcher(Func<Task> action)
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
        RunOnDispatcher(() => _main.DisposeAsync().AsTask());
        Directory.Delete(_directory, recursive: true);
    }
}
