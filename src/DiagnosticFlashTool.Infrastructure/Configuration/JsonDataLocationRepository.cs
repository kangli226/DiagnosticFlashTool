using System.Text.Json;
using System.Text.Json.Serialization;

namespace DiagnosticFlashTool.Infrastructure.Configuration;

/// <summary>
/// 在固定的用户目录中保存数据根目录入口，使设置文件随数据目录切换后仍可在启动时定位。
/// </summary>
public sealed class JsonDataLocationRepository(AppConfigurationPaths paths)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public string? Load()
    {
        var locationFilePath = paths.ApplicationDataLocationFilePath;
        if (!File.Exists(locationFilePath))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(locationFilePath);
            var location = JsonSerializer.Deserialize<ApplicationDataLocation>(json, JsonOptions);
            var directory = location?.ApplicationDataDirectory;
            if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory))
            {
                return null;
            }

            return Path.GetFullPath(directory);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    public void Save(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Path.IsPathFullyQualified(directory))
        {
            throw new ArgumentException("应用数据目录必须使用绝对路径。", nameof(directory));
        }

        var location = new ApplicationDataLocation { ApplicationDataDirectory = Path.GetFullPath(directory) };
        var json = JsonSerializer.Serialize(location, JsonOptions);
        var locationFilePath = paths.ApplicationDataLocationFilePath;
        Directory.CreateDirectory(paths.DefaultApplicationDataDirectory);

        // 完整写入临时文件后再替换，写入失败时还能读取上次保存的目录。
        var temporaryPath = locationFilePath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, locationFilePath, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private sealed record ApplicationDataLocation
    {
        [JsonPropertyName("applicationDataDirectory")]
        public string? ApplicationDataDirectory { get; init; }
    }
}
