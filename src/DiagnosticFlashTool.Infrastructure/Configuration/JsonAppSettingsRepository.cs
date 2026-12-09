using System.Text.Json;
using System.Text.Json.Serialization;

namespace DiagnosticFlashTool.Infrastructure.Configuration;

/// <summary>读写当前数据目录的本机设置。</summary>
public sealed class JsonAppSettingsRepository(AppConfigurationPaths paths)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private static readonly string LegacySettingsFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DiagnosticFlashTool",
        "settings.json");

    public (AppSettingsSnapshot? Settings, bool NeedsMigration) Load(bool allowLegacy)
    {
        var needsMigration = allowLegacy && !File.Exists(paths.SettingsFilePath);
        var filePath = needsMigration ? LegacySettingsFilePath : paths.SettingsFilePath;
        if (!File.Exists(filePath))
        {
            return default;
        }

        var settings = JsonSerializer.Deserialize<AppSettingsSnapshot>(File.ReadAllText(filePath), JsonOptions);
        return (settings, needsMigration && settings is not null);
    }

    public void Save(AppSettingsSnapshot settings) =>
        WriteSettingsFile(paths.SettingsFilePath, JsonSerializer.SerializeToUtf8Bytes(settings, JsonOptions));

    /// <summary>保存目标目录的设置，再将启动入口指向该目录。</summary>
    /// <remarks>更新入口失败时恢复目标目录原有的设置文件。</remarks>
    public void SaveAndSelectDataDirectory(AppSettingsSnapshot settings)
    {
        var path = paths.SettingsFilePath;
        var previousSettings = File.Exists(path) ? File.ReadAllBytes(path) : null;
        Save(settings);
        try
        {
            new JsonDataLocationRepository(paths).Save(paths.ApplicationDataDirectory);
        }
        catch (Exception commitError)
        {
            try
            {
                if (previousSettings is null)
                {
                    File.Delete(path);
                }
                else
                {
                    WriteSettingsFile(path, previousSettings);
                }
            }
            catch (Exception rollbackError)
            {
                throw new AggregateException("保存目录入口及恢复目标设置均失败。", commitError, rollbackError);
            }
            throw;
        }
    }

    private static void WriteSettingsFile(string path, byte[] contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = path + $".{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temporaryPath, contents);
            File.Move(temporaryPath, path, overwrite: true);
        }
        catch
        {
            try
            {
                File.Delete(temporaryPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 保留引起保存失败的原始错误。
            }
            throw;
        }
    }
}

/// <summary>对应 settings.json 中持久化的本机选项。</summary>
public sealed class AppSettingsSnapshot
{
    [JsonPropertyName("UserRole")]
    public string? UserRole { get; set; }
    [JsonPropertyName("KeepRunningInTray")]
    public bool KeepRunningInTray { get; set; }
    [JsonPropertyName("AutoSearchBaudRate")]
    public bool? AutoSearchBaudRate { get; set; }
    [JsonPropertyName("BaudRateSelectionMode")]
    public string? BaudRateSelectionMode { get; set; }
    [JsonPropertyName("LogFileEnabled")]
    public bool LogFileEnabled { get; set; } = true;
    [JsonPropertyName("LogFilePath")]
    public string? LogFilePath { get; set; }
    [JsonPropertyName("LogRetentionDays")]
    public int? LogRetentionDays { get; set; }
    [JsonPropertyName("LogMaxFileSizeMb")]
    public int? LogMaxFileSizeMb { get; set; }
    [JsonPropertyName("LogAutoScrollEnabled")]
    public bool LogAutoScrollEnabled { get; set; } = true;
    [JsonPropertyName("SelectedDeviceType")]
    public string? SelectedDeviceType { get; set; }
    [JsonPropertyName("SelectedBaudRate")]
    public string? SelectedBaudRate { get; set; }
    [JsonPropertyName("SelectedCanChannel")]
    public string? SelectedCanChannel { get; set; }
    [JsonPropertyName("CanFdDataBaudRate")]
    public string? CanFdDataBaudRate { get; set; }
    [JsonPropertyName("UseBitRateSwitch")]
    public bool? UseBitRateSwitch { get; set; }
    [JsonPropertyName("ProjectConfigPath")]
    public string? ProjectConfigPath { get; set; }
    [JsonPropertyName("FlowConfigDirectory")]
    public string? FlowConfigDirectory { get; set; }
}
