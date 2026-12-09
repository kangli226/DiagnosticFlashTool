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

    /// <summary>读取当前项目配置。</summary>
    /// <param name="requireExisting">显式选择配置文件时要求文件存在且包含项目数组。</param>
    public List<ProjectConfigEntry> LoadAll(bool requireExisting = false)
    {
        var projectFilePath = _paths.ProjectConfigPath;
        if (!requireExisting && !File.Exists(projectFilePath))
        {
            return [];
        }

        var json = File.ReadAllText(projectFilePath);
        var projects = JsonSerializer.Deserialize<List<ProjectConfigEntry>>(json, JsonOptions);
        if (requireExisting && projects is null)
        {
            throw new InvalidDataException("项目配置必须包含项目数组。");
        }

        return projects ?? [];
    }

    public void SaveAll(IEnumerable<ProjectConfigEntry> projects)
    {
        var projectFilePath = _paths.ProjectConfigPath;
        var json = JsonSerializer.Serialize(projects, JsonOptions);
        Directory.CreateDirectory(Path.GetDirectoryName(projectFilePath)!);
        File.WriteAllText(projectFilePath, json);
    }
}
