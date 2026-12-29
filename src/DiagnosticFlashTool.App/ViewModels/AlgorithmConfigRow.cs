namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>保存算法目录项。脚本的完整路径用于文件操作，相对路径只用于展示。</summary>
public sealed record AlgorithmConfigRow(string Group, string Name, string Source, string? RelativePath = null)
{
    public const string Security = "安全算法";
    public const string Crc = "CRC 算法";

    public bool IsScript => RelativePath is not null;
    public string Category => IsScript ? $"{Group}脚本" : $"内置{Group}";
    public string SourceLabel => IsScript ? "Lua" : "内置";
    public string DisplaySource => RelativePath ?? Source;
    public string Status => IsScript ? "已发现" : "可用";
    public DiagnosticStatusKind StatusKind => IsScript ? DiagnosticStatusKind.Running : DiagnosticStatusKind.Success;
}
