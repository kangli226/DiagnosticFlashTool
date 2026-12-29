using System.IO;
using DiagnosticFlashTool.Core.Algorithms;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Infrastructure.Security;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>按类别和名称定位项目算法。引用、检查和运行时注册都使用相同的名称规则。</summary>
internal sealed record ProjectAlgorithm(string Name, bool IsCrc, ProjectSeedKeyDllConfig? Dll = null, ProjectCrcConfig? Crc = null)
{
    internal static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    internal bool IsBuiltIn => Dll is null && Crc is null;
    internal string Group => IsCrc ? AlgorithmConfigRow.Crc : AlgorithmConfigRow.Security;
    internal string Source => IsBuiltIn ? "内置" : IsCrc ? "自定义" : "外部 DLL";

    internal static IEnumerable<ProjectAlgorithm> List(ProjectConfigEntry? project)
    {
        foreach (var name in new SeedKeyAlgorithmRegistry().RegisteredNames)
        {
            yield return new(name, false);
        }
        foreach (var name in new CrcAlgorithmRegistry().RegisteredNames)
        {
            yield return new(name, true);
        }
        if (project is null)
        {
            yield break;
        }
        foreach (var dll in project.GetSeedKeyDlls())
        {
            yield return new(dll.AlgorithmName?.Trim() ?? "", false, Dll: dll);
        }
        foreach (var crc in project.CrcAlgorithms ?? [])
        {
            yield return new(crc.AlgorithmName?.Trim() ?? "", true, Crc: crc);
        }
    }

    internal bool SameKey(ProjectAlgorithm other) => IsCrc == other.IsCrc && Names.Equals(Name, other.Name);

    internal bool Matches(string? security, string? crc) =>
        Name.Length > 0 && Names.Equals(Name, (IsCrc ? crc : security)?.Trim());

    internal ICrcAlgorithm CreateCrc() =>
        Crc is null ? new CrcAlgorithmRegistry().Resolve(Name) : new ConfiguredCrcAlgorithm(Crc);

    internal DllSeedKeyAlgorithm CreateDll(string projectPath, out string platform)
    {
        var algorithm = DllSeedKeyAlgorithm.FromProjectConfig(Dll!, projectPath);
        platform = algorithm.InspectArchitecture();
        return algorithm;
    }

    internal static bool IsConfigError(Exception ex) =>
        ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException
            or FormatException or OverflowException or BadImageFormatException;

    internal static string Describe(Exception error) => error switch
    {
        FileNotFoundException => "找不到 DLL 文件，请检查文件路径。",
        BadImageFormatException => "请使用有效的原生 x86 或 x64 DLL。",
        UnauthorizedAccessException => "无法读取 DLL，请检查访问权限。",
        FormatException or OverflowException => "安全等级格式无效。",
        _ => error.Message
    };
}
