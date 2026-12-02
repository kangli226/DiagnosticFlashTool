namespace DiagnosticFlashTool.Product.EcuX.ViewModels;

/// <summary>表示步骤表格中的一条刷写状态。</summary>
/// <remarks>
/// 以步骤 ID 关联执行消息。初始状态为待执行，状态更新时通知界面。
/// </remarks>
public sealed class FlashStepStatusRow : ObservableObject
{
    private string _status = "待执行";

    public required int Id { get; init; }
    public required string Name { get; init; }

    public string Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }
}
