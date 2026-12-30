using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

public sealed class ProjectFlowStepTests
{
    [Fact]
    public void RepeatedServicesAndIds_KeepTheirPositionsAndIndependentStates()
    {
        var config = BuiltInFlowStepTemplateCatalog.FindById("session.extended")!.CreateStep(5);
        var first = ProjectFlowStep.FromConfig(config, 0);
        var repeated = ProjectFlowStep.FromConfig(config, 11);
        first.SetStatus(DiagnosticStatusKind.Success);

        Assert.Equal(1, first.Sequence);
        Assert.Equal(12, repeated.Sequence);
        Assert.Equal("0x10 / 0x03", repeated.ServiceText);
        Assert.Equal("完成", first.StatusText);
        Assert.Equal("待执行", repeated.StatusText);
    }

    [Fact]
    public void Routine_ShowsOnlyKnownBytesOfTheRoutineId()
    {
        var config = new FlashStepConfig
        {
            Name = "项目例程", Service = "0X31", SubService = "0X01", Extend = ["FF 00", "${application.crc}"]
        };
        Assert.Equal("0x31 / 0x01 · FF00", ProjectFlowStep.FromConfig(config, 0).ServiceText);
        config.Extend = ["FF", "${application.crc}"];
        Assert.Equal("0x31 / 0x01", ProjectFlowStep.FromConfig(config, 1).ServiceText);
    }

    [Theory]
    [InlineData("download.driver", DiagnosticStatusKind.Error)]
    [InlineData("download.application", DiagnosticStatusKind.Warning)]
    public void Download_TracksEachBlockAndKeepsInterruptedPhaseUntilReset(string template, DiagnosticStatusKind result)
    {
        var step = ProjectFlowStep.FromConfig(BuiltInFlowStepTemplateCatalog.FindById(template)!.CreateStep(1), 0);
        const string summary = "0x34 → 0x36 → 0x37";
        Assert.Equal(summary, step.ServiceText);
        step.SetStatus(DiagnosticStatusKind.Running, downloadPhase: FirmwareDownloadPhase.RequestTransferExit);
        Assert.StartsWith("0x37", step.ServiceText);
        step.SetStatus(DiagnosticStatusKind.Running, downloadPhase: FirmwareDownloadPhase.RequestDownload);
        Assert.StartsWith("0x34", step.ServiceText);
        step.SetStatus(DiagnosticStatusKind.Running, downloadPhase: FirmwareDownloadPhase.TransferData);
        step.SetStatus(result, "传输中断");
        Assert.StartsWith("0x36", step.ServiceText);
        Assert.Equal("传输中断", step.ResultDetail);
        step.SetStatus(DiagnosticStatusKind.Neutral);
        Assert.Equal(summary, step.ServiceText);
        Assert.Null(step.ResultDetail);
    }
}
