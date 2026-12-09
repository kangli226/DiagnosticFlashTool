using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Core.Flashing;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

public sealed class FlashDiagnosticsFilterTests
{
    [Fact]
    public void CommunicationFiltersHideTesterPresentAndShowNegativeResponses()
    {
        var diagnostics = new FlashDiagnosticsViewModel();
        AddCommunication(diagnostics, isResponse: false, 0x3E, 0x80);
        AddCommunication(diagnostics, isResponse: true, 0x7E, 0x00);
        AddCommunication(diagnostics, isResponse: true, 0x7F, 0x3E, 0x12);
        AddCommunication(diagnostics, isResponse: false, 0x10, 0x03);
        AddCommunication(diagnostics, isResponse: true, 0x7F, 0x10, 0x78);

        Assert.Equal(["10 03", "7F 10 78"],
            diagnostics.VisibleCommunications.Select(row => row.FullDataText));
        Assert.Equal("2 条", diagnostics.VisibleCommunicationCountText);

        diagnostics.NegativeResponsesOnly = true;

        Assert.Equal(["7F 10 78"], diagnostics.VisibleCommunications.Select(row => row.FullDataText));
        Assert.Equal("1 条", diagnostics.VisibleCommunicationCountText);

        diagnostics.HideTesterPresent = false;
        diagnostics.NegativeResponsesOnly = false;

        Assert.Equal(5, diagnostics.VisibleCommunications.Count);
        Assert.Equal("5 条", diagnostics.VisibleCommunicationCountText);
    }

    [Fact]
    public void CommunicationFiltersRespectSelectedNodeForNewRecords()
    {
        var diagnostics = new FlashDiagnosticsViewModel();
        var timestamp = DateTimeOffset.Now;
        diagnostics.ReportNode(0, "节点一", isComplete: false, timestamp: timestamp);
        diagnostics.ReportNode(1, "节点二", isComplete: false, timestamp: timestamp);
        diagnostics.AddCommunication(new FlashCommunication(0, timestamp, false, new byte[] { 0x10, 0x03 }));
        diagnostics.AddCommunication(new FlashCommunication(1, timestamp, false, new byte[] { 0x22, 0xF1, 0x90 }));

        diagnostics.SelectedNode = diagnostics.Nodes[0];
        diagnostics.AddCommunication(new FlashCommunication(1, timestamp, true, new byte[] { 0x62, 0xF1, 0x90 }));

        Assert.Equal(["10 03"], diagnostics.VisibleCommunications.Select(row => row.FullDataText));
        Assert.Equal("1 条", diagnostics.VisibleCommunicationCountText);
    }

    private static void AddCommunication(FlashDiagnosticsViewModel diagnostics, bool isResponse, params byte[] payload)
    {
        diagnostics.AddCommunication(new FlashCommunication(null, DateTimeOffset.Now, isResponse, payload));
    }
}
