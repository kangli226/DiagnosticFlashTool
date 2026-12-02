namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>表示算法配置表格中的一项。</summary>
/// <remarks>
/// 表格使用类别、来源和状态说明算法来自内置注册表还是脚本目录。
/// </remarks>
public sealed class AlgorithmConfigRow
{
    public AlgorithmConfigRow(string category, string name, string source, string status)
    {
        Category = category;
        Name = name;
        Source = source;
        Status = status;
    }

    public string Category { get; }
    public string Name { get; }
    public string Source { get; }
    public string Status { get; }
}
