using System.Text.Json;
using System.Text.Json.Serialization;

namespace DiagnosticFlashTool.Infrastructure.Configuration;

/// <summary>在固定的用户目录中读取和保存数据根目录入口。</summary>
/// <remarks>
/// 入口缺失或无效时返回空值，调用方据此使用默认目录。保存时在同一目录写好临时文件后再替换入口。
/// </remarks>
public sealed class JsonDataLocationRepository(AppConfigurationPaths paths)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    /// <summary>读取上次保存的数据根目录。</summary>
    /// <returns>规范化后的绝对路径。入口缺失或内容无效时返回 <see langword="null"/>，由调用方使用默认目录。</returns>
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
            return NormalizeDirectory(location?.ApplicationDataDirectory);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException
            or FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>保存选用的数据根目录。</summary>
    /// <param name="directory">数据根目录的绝对路径。</param>
    /// <exception cref="ArgumentException">目录路径无效。</exception>
    public void Save(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);

        var fullDirectory = NormalizeDirectory(directory)
            ?? throw new ArgumentException("应用数据目录必须使用绝对路径。", nameof(directory));
        var location = new ApplicationDataLocation { ApplicationDataDirectory = fullDirectory };
        var json = JsonSerializer.Serialize(location, JsonOptions);

        var locationFilePath = paths.ApplicationDataLocationFilePath;
        Directory.CreateDirectory(paths.DefaultApplicationDataDirectory);

        // 在同一目录完整写入临时文件后再替换，写入失败时保留上次保存的入口。
        var temporaryPath = locationFilePath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, locationFilePath, overwrite: true);
        }
        catch
        {
            CleanUpTemporaryFile(temporaryPath);
            throw;
        }
    }

    private static string? NormalizeDirectory(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory))
        {
            return null;
        }

        return Path.GetFullPath(directory);
    }

    private static void CleanUpTemporaryFile(string temporaryPath)
    {
        try
        {
            File.Delete(temporaryPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 让调用方收到原始的写入或替换异常。
        }
    }

    /// <summary>表示 data-location.json 中的数据根目录入口。</summary>
    /// <remarks>
    /// <c>applicationDataDirectory</c> 保存启动时使用的绝对路径。有效性由仓储读取时检查。
    /// </remarks>
    private sealed record ApplicationDataLocation
    {
        [JsonPropertyName("applicationDataDirectory")]
        public string? ApplicationDataDirectory { get; init; }
    }
}
