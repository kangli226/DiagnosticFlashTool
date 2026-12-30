using System.Text.Json;
using System.Text.Json.Nodes;
using DiagnosticFlashTool.Core.Can;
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

        if (projects?.Any(project => project?.AdditionalSeedKeyDlls?.Any(item => item is null) == true
            || project?.CrcAlgorithms?.Any(item => item is null) == true) == true)
        {
            throw new InvalidDataException("项目算法列表包含空条目。");
        }
        return projects ?? [];
    }

    /// <summary>只更新目标项目的算法字段。文件保存成功后才发布新的内存配置。</summary>
    public void SaveAlgorithms(ProjectConfigEntry project, IReadOnlyList<ProjectSeedKeyDllConfig> dlls,
        IReadOnlyList<ProjectCrcConfig> crcs)
    {
        var first = dlls.FirstOrDefault();
        var additional = dlls.Count > 1 ? dlls.Skip(1).ToList() : null;
        var crcList = crcs.Count > 0 ? crcs.ToList() : null;
        UpdateProject(project, (target, _) =>
        {
            Set(target, "SeedKeyDll", first);
            Set(target, "AdditionalSeedKeyDlls", additional);
            Set(target, "CrcAlgorithms", crcList);
        });

        project.SeedKeyDll = first;
        project.AdditionalSeedKeyDlls = additional;
        project.CrcAlgorithms = crcList;
    }

    /// <summary>只提交当前项目中已编辑的刷写字段，保留额外算法、供应商扩展和其他项目。</summary>
    public void SaveFlashConfiguration(ProjectConfigEntry original, ProjectConfigEntry edited)
    {
        UpdateProject(original, (target, current) =>
        {
            // 工作区加载时会把旧写法 CAN FD 规范化，比较前使用同一规则。
            current.CanProtocol = CanProtocolExtensions.Parse(current.CanProtocol).ToConfigValue();
            var before = JsonSerializer.SerializeToNode(original, JsonOptions)!.AsObject();
            if (!JsonNode.DeepEquals(before, JsonSerializer.SerializeToNode(current, JsonOptions)))
            {
                throw new InvalidDataException("刷写配置已变化，请重新加载项目后再试。");
            }

            var after = JsonSerializer.SerializeToNode(edited, JsonOptions)!.AsObject();
            foreach (var key in new[] { "CanProtocol", "BaudRate", "PhysicalRequestId", "FunctionalRequestId",
                "ResponseAddressId", "DriverSignaturePath",
                "ApplicationSignaturePath", "P2ClientMs", "P2StarClientMs", "TesterPresentIntervalMs" })
            {
                if (!JsonNode.DeepEquals(before[key], after[key]))
                {
                    if (after[key] is { } value)
                    {
                        target[key] = value.DeepClone();
                    }
                    else
                    {
                        target.Remove(key);
                    }
                }
            }

            if (edited.SeedKeyDll is { } dll && dll.DllPath != original.SeedKeyDll?.DllPath)
            {
                if (target["SeedKeyDll"] is JsonObject existing)
                {
                    existing["DllPath"] = dll.DllPath;
                }
                else
                {
                    Set(target, "SeedKeyDll", dll);
                }
            }
        });
    }

    private void UpdateProject(ProjectConfigEntry project, Action<JsonObject, ProjectConfigEntry> update)
    {
        var path = _paths.ProjectConfigPath;
        var projects = JsonNode.Parse(File.ReadAllText(path), new JsonNodeOptions { PropertyNameCaseInsensitive = true },
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonArray
            ?? throw new InvalidDataException("项目配置必须包含项目数组。");
        var matches = projects.OfType<JsonObject>().Where(node =>
            string.Equals(node["ProjectName"]?.GetValue<string>(), project.ProjectName, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count != 1 || matches[0].Deserialize<ProjectConfigEntry>(JsonOptions) is not { } current
            || current.BootConfigFile != project.BootConfigFile
            || !current.GetSeedKeyDlls().SequenceEqual(project.GetSeedKeyDlls())
            || !(current.CrcAlgorithms ?? []).SequenceEqual(project.CrcAlgorithms ?? []))
        {
            throw new InvalidDataException("项目或算法配置已变化，请重新加载项目后再试。");
        }

        update(matches[0], current);

        // 同目录替换，避免磁盘写入中断时截断原有项目列表。
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, projects.ToJsonString(JsonOptions));
            File.Replace(temporary, path, null);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static void Set<T>(JsonObject target, string key, T? value)
    {
        if (value is null)
        {
            target.Remove(key);
        }
        else
        {
            target[key] = JsonSerializer.SerializeToNode(value, JsonOptions);
        }
    }

    public void SaveAll(IEnumerable<ProjectConfigEntry> projects)
    {
        var projectFilePath = _paths.ProjectConfigPath;
        var json = JsonSerializer.Serialize(projects, JsonOptions);
        Directory.CreateDirectory(Path.GetDirectoryName(projectFilePath)!);
        File.WriteAllText(projectFilePath, json);
    }
}
