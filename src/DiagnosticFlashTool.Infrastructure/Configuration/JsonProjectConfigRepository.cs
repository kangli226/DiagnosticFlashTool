using System.Text.Json;
using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.Infrastructure.Configuration;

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
