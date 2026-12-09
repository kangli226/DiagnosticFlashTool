using System.IO;
using System.Windows.Threading;
using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Infrastructure.Configuration;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

public sealed class DeveloperOptionsCanTypeTests
{
    [Fact]
    public void ManualSend_UsesSelectedCanTypeAndInfersFrameFormatFromId()
    {
        var directory = Path.Combine(Path.GetTempPath(), "DiagnosticFlashTool.App.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var paths = new AppConfigurationPaths
        {
            DefaultApplicationDataDirectory = directory,
            RootDirectory = directory
        };
        File.WriteAllText(paths.SettingsFilePath, "{\"LogFileEnabled\":false}");
        new JsonBootConfigRepository(paths).Save("manual-send.json", new BootConfig { Name = "手工发送测试" });
        new JsonProjectConfigRepository(paths).SaveAll(
        [
            new()
            {
                ProjectName = "手工发送测试",
                BootConfigFile = "manual-send.json",
                CanProtocol = "CANFD",
                PhysicalRequestId = "0",
                FunctionalRequestId = "0x7DF",
                ResponseAddressId = "0x7E8"
            }
        ]);

        var previousDirectory = AppConfigurationPaths.TestRootDirectory;
        AppConfigurationPaths.TestRootDirectory = directory;
        MainViewModel? viewModel = null;
        try
        {
            viewModel = new MainViewModel();
            var initializedViewModel = viewModel;
            RunOnDispatcher(async () =>
            {
                await initializedViewModel.InitializeAsync();
                initializedViewModel.Workspace.SelectedUserRole = "系统管理员";
                initializedViewModel.Workspace.SelectedDeviceType = "Mock";

                var session = initializedViewModel.ProjectFirmwareFlash.Session;
                session.ConnectCommand.Execute(null);
                await WaitUntilAsync(() => !session.ConnectCommand.IsRunning);
                Assert.True(initializedViewModel.Workspace.IsConnected, initializedViewModel.Workspace.StatusText);

                var developerOptions = initializedViewModel.DeveloperOptions;
                Assert.Equal("CAN 原始报文", developerOptions.SelectedCommunicationView);
                Assert.True(developerOptions.IsCanFrameView);
                Assert.False(developerOptions.IsUdsCommunicationView);
                developerOptions.SelectedCommunicationView = "刷写 UDS";
                Assert.False(developerOptions.IsCanFrameView);
                Assert.True(developerOptions.IsUdsCommunicationView);
                developerOptions.SelectedCommunicationView = "CAN 原始报文";
                developerOptions.IsUdsCommunicationView = true;
                Assert.Equal("刷写 UDS", developerOptions.SelectedCommunicationView);
                Assert.False(developerOptions.IsCanFrameView);
                Assert.True(developerOptions.IsUdsCommunicationView);
                developerOptions.IsCanFrameView = true;
                Assert.Equal("CAN 原始报文", developerOptions.SelectedCommunicationView);
                Assert.Equal("CANFD", developerOptions.ManualFrameCanProtocol);
                developerOptions.ManualFrameId = "18DAF110";
                developerOptions.ManualFrameData = "02 10 03";
                developerOptions.SendManualFrameCommand.Execute(null);
                await WaitUntilAsync(() => !developerOptions.SendManualFrameCommand.IsRunning);

                var extendedFrame = Assert.Single(developerOptions.Frames.Where(frame => frame.Direction == "TX"));
                Assert.Equal("扩展帧", extendedFrame.FormatText);
                Assert.Equal("CAN FD", extendedFrame.ProtocolText);

                developerOptions.ToggleFrameFilterCommand.Execute(null);
                developerOptions.ManualFrameId = "0";
                developerOptions.SendManualFrameCommand.Execute(null);
                await WaitUntilAsync(() => !developerOptions.SendManualFrameCommand.IsRunning);

                var zeroIdFrame = Assert.Single(developerOptions.Frames.Where(frame => frame.Direction == "TX"));
                Assert.Equal("0x00000000", zeroIdFrame.IdText);

                developerOptions.ToggleFrameFilterCommand.Execute(null);
                developerOptions.ManualFrameCanProtocol = "CAN";
                developerOptions.ManualFrameId = "7E0";
                developerOptions.SendManualFrameCommand.Execute(null);
                await WaitUntilAsync(() => !developerOptions.SendManualFrameCommand.IsRunning);

                var sentFrames = developerOptions.Frames.Where(frame => frame.Direction == "TX").ToArray();
                Assert.Single(sentFrames);
                Assert.Equal("标准帧", sentFrames[0].FormatText);
                Assert.Equal("CAN", sentFrames[0].ProtocolText);

                session.ToggleConnectionCommand.Execute(null);
                await WaitUntilAsync(() => !session.ToggleConnectionCommand.IsRunning);
                initializedViewModel.Workspace.SelectedProject!.CanProtocol = "CAN";
                session.ConnectCommand.Execute(null);
                await WaitUntilAsync(() => !session.ConnectCommand.IsRunning);
                Assert.True(initializedViewModel.Workspace.IsConnected, initializedViewModel.Workspace.StatusText);

                developerOptions.ManualFrameCanProtocol = "CANFD";
                var sentFrameCount = developerOptions.Frames.Count(frame => frame.Direction == "TX");
                developerOptions.SendManualFrameCommand.Execute(null);
                await WaitUntilAsync(() => !developerOptions.SendManualFrameCommand.IsRunning);

                Assert.Equal(sentFrameCount, developerOptions.Frames.Count(frame => frame.Direction == "TX"));
                Assert.Equal(DiagnosticStatusKind.Error, initializedViewModel.Workspace.StatusKind);
                Assert.Contains("当前连接为经典 CAN", initializedViewModel.Workspace.StatusText);
            });
        }
        finally
        {
            AppConfigurationPaths.TestRootDirectory = previousDirectory;
            if (viewModel is not null)
            {
                var initializedViewModel = viewModel;
                RunOnDispatcher(() => initializedViewModel.DisposeAsync().AsTask());
            }

            Directory.Delete(directory, recursive: true);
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
}
