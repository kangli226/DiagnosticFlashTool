using System.Text.Json;
using System.Text.Json.Nodes;
using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.Infrastructure.Configuration;

/// <summary>读取、保存和复制 BOOT 文件。</summary>
/// <remarks>
/// 相对文件名从当前 BOOT 目录查找。也可以直接传入绝对路径。
/// </remarks>
public sealed class JsonBootConfigRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true
    };

    private readonly AppConfigurationPaths _paths;

    public JsonBootConfigRepository(AppConfigurationPaths paths)
    {
        _paths = paths;
    }

    /// <summary>
    /// 获取 BOOT 配置目录下的所有 JSON 配置文件名。
    /// </summary>
    /// <returns>按名称排序的配置文件名；目录不存在时返回空列表。</returns>
    public List<string> ListConfigFileNames()
    {
        var bootDirectory = _paths.BootConfigDirectory;
        if (!Directory.Exists(bootDirectory))
        {
            return [];
        }

        return Directory.EnumerateFiles(bootDirectory, "*.json")
            .Select(filePath => Path.GetFileName(filePath))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// 从 JSON 文件加载一份 BOOT 刷写流程配置。
    /// </summary>
    /// <param name="fileName">配置文件名，或配置文件的绝对路径。</param>
    /// <returns>反序列化后的 BOOT 配置。</returns>
    /// <exception cref="FileNotFoundException">目标配置文件不存在。</exception>
    /// <exception cref="InvalidDataException">配置文件不能反序列化为有效对象。</exception>
    /// <exception cref="JsonException">配置文件包含无效 JSON。</exception>
    public BootConfig Load(string fileName)
    {
        var path = GetBootFilePath(fileName);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("BOOT config file not found.", path);
        }

        var json = File.ReadAllText(path);
        var config = JsonSerializer.Deserialize<BootConfig>(json, JsonOptions)
            ?? throw new InvalidDataException($"Invalid BOOT config: {path}");

        // 旧配置可能未声明名称，使用文件名保证日志和界面始终有可识别的名称。
        if (string.IsNullOrWhiteSpace(config.Name))
        {
            config.Name = Path.GetFileNameWithoutExtension(path);
        }

        return config;
    }

    /// <summary>
    /// 保存 BOOT 刷写流程配置。
    /// </summary>
    /// <param name="fileName">配置文件名，或配置文件的绝对路径。</param>
    /// <param name="config">要保存的完整 BOOT 配置。</param>
    /// <remarks>
    /// 已有文件只替换 <c>flow</c> 数组，保留 <c>scripts</c> 和其他字段。新文件写入完整配置。
    /// </remarks>
    public void Save(string fileName, BootConfig config)
    {
        var path = GetBootFilePath(fileName);
        if (File.Exists(path))
        {
            var existingConfig = ReadBootJsonObject(path);
            existingConfig["flow"] = JsonSerializer.SerializeToNode(config.Flow, JsonOptions);
            File.WriteAllText(path, existingConfig.ToJsonString(JsonOptions));
            return;
        }

        var json = JsonSerializer.Serialize(config, JsonOptions);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }

    /// <summary>
    /// 以现有 BOOT JSON 为快照创建独立配置，并更新新配置的名称。
    /// </summary>
    /// <remarks>
    /// 直接复制源 JSON，以保留产品自定义字段。
    /// </remarks>
    public void SaveSnapshot(string sourceFileName, string targetFileName, string configName)
    {
        var snapshotJson = CreateSnapshotJson(sourceFileName, configName);
        SaveSnapshotJson(targetFileName, snapshotJson);
    }

    /// <summary>
    /// 建立新配置草稿时复制源文件内容。用户稍后保存时使用这份副本。
    /// </summary>
    public string CreateSnapshotJson(string sourceFileName, string configName)
    {
        var sourcePath = GetBootFilePath(sourceFileName);
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("BOOT config file not found.", sourcePath);
        }

        var snapshot = ReadBootJsonObject(sourcePath);
        snapshot["name"] = configName;
        return snapshot.ToJsonString(JsonOptions);
    }

    /// <summary>
    /// 将内存中的 JSON 快照写入目标 BOOT 配置文件。
    /// </summary>
    public void SaveSnapshotJson(string targetFileName, string snapshotJson)
    {
        var snapshot = JsonNode.Parse(snapshotJson) as JsonObject
            ?? throw new InvalidDataException("Invalid BOOT config snapshot.");
        var targetPath = GetBootFilePath(targetFileName);
        Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
        File.WriteAllText(targetPath, snapshot.ToJsonString(JsonOptions));
    }

    private string GetBootFilePath(string fileName)
    {
        return Path.IsPathRooted(fileName)
            ? fileName
            : Path.Combine(_paths.BootConfigDirectory, fileName);
    }

    private static JsonObject ReadBootJsonObject(string path)
    {
        var json = File.ReadAllText(path);
        var documentOptions = new JsonDocumentOptions
        {
            CommentHandling = JsonOptions.ReadCommentHandling,
            AllowTrailingCommas = JsonOptions.AllowTrailingCommas
        };
        return JsonNode.Parse(json, documentOptions: documentOptions) as JsonObject
            ?? throw new InvalidDataException($"Invalid BOOT config: {path}");
    }
}
