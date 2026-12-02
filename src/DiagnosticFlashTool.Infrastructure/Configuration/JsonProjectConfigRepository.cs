using System.Text.Json;
using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.Infrastructure.Configuration;

/// <summary>读取和保存当前配置路径的项目列表。</summary>
/// <remarks>
/// 每次操作都重新解析当前项目文件路径，数据目录切换后可继续使用同一仓储。文件缺失时返回空列表。
/// </remarks>
public sealed class JsonProjectConfigRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true
    };

    private readonly AppConfigurationPaths _paths;

    public JsonProjectConfigRepository(AppConfigurationPaths paths)
    {
        _paths = paths;
    }

    public List<ProjectConfigEntry> LoadAll()
    {
        var projectFilePath = _paths.ProjectConfigPath;
        if (!File.Exists(projectFilePath))
        {
            return [];
        }

        var json = File.ReadAllText(projectFilePath);
        return JsonSerializer.Deserialize<List<ProjectConfigEntry>>(json, JsonOptions) ?? [];
    }

    public void SaveAll(IEnumerable<ProjectConfigEntry> projects)
    {
        var projectFilePath = _paths.ProjectConfigPath;
        var json = JsonSerializer.Serialize(projects, JsonOptions);
        Directory.CreateDirectory(Path.GetDirectoryName(projectFilePath)!);
        File.WriteAllText(projectFilePath, json);
    }
}
