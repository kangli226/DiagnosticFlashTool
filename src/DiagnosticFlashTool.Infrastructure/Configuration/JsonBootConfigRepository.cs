using System.Text.Json;
using System.Text.Json.Nodes;
using DiagnosticFlashTool.Core.Configuration;

namespace DiagnosticFlashTool.Infrastructure.Configuration;

/// <summary>读取和保存 BOOT 文件。</summary>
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
    /// <param name="requireExisting">显式选择 BOOT 目录时要求能够枚举该目录。</param>
    public List<string> ListConfigFileNames(bool requireExisting = false)
    {
        var bootDirectory = _paths.BootConfigDirectory;
        if (!requireExisting && !Directory.Exists(bootDirectory))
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
        if (config.Flow is null || config.Flow.Any(step => step is null))
        {
            throw new InvalidDataException($"BOOT 配置的 flow 必须包含有效的步骤数组：{path}");
        }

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
    /// <exception cref="InvalidDataException">已有配置不是对象，或包含多个大小写等价的 flow 字段。</exception>
    public void Save(string fileName, BootConfig config)
    {
        var path = GetBootFilePath(fileName);
        if (File.Exists(path))
        {
            var existingConfig = ReadBootJsonObject(path, out var flowKey);
            existingConfig[flowKey] = JsonSerializer.SerializeToNode(config.Flow, JsonOptions);
            JsonConfigFile.Write(path, existingConfig.ToJsonString(JsonOptions), replaceExisting: true);
            return;
        }

        var json = JsonSerializer.Serialize(config, JsonOptions);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        JsonConfigFile.Write(path, json, replaceExisting: false);
    }

    private string GetBootFilePath(string fileName)
    {
        return Path.IsPathRooted(fileName)
            ? fileName
            : Path.Combine(_paths.BootConfigDirectory, fileName);
    }

    private static JsonObject ReadBootJsonObject(string path, out string flowKey)
    {
        var json = File.ReadAllText(path);
        var documentOptions = new JsonDocumentOptions
        {
            CommentHandling = JsonOptions.ReadCommentHandling,
            AllowTrailingCommas = JsonOptions.AllowTrailingCommas
        };
        var root = JsonElement.Parse(json, documentOptions);
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"Invalid BOOT config: {path}");
        }

        // 在转成字典前检查原始属性，避免重复键丢失或误改供应商的扩展字段。
        string? originalKey = null;
        foreach (var property in root.EnumerateObject())
        {
            if (!property.Name.Equals("flow", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (originalKey is not null)
            {
                throw new InvalidDataException("BOOT 配置有多个 flow 字段，请只保留一个后重试。");
            }

            originalKey = property.Name;
        }

        flowKey = originalKey ?? "flow";
        return JsonObject.Create(root)!;
    }
}
