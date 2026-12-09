namespace DiagnosticFlashTool.Infrastructure.Configuration;

/// <summary>统一计算安装资源和运行配置路径。</summary>
/// <remarks>
/// <c>settings.json</c> 和默认配置随当前数据根目录定位。显式指定的项目文件或 BOOT 目录优先。
/// </remarks>
public sealed class AppConfigurationPaths
{
    private const string ResourcesDirectoryName = "resources";
    private const string ProjectConfigFileName = "projects.json";
    private const string BootConfigDirectoryName = "Boot";
    private const string ScriptDirectoryName = "Scripts";

    // 测试同步创建实例时可指定临时目录，避免读写用户配置和安装资源。
    [ThreadStatic]
    internal static string? TestRootDirectory;

    public string RootDirectory { get; init; } = TestRootDirectory ?? AppContext.BaseDirectory;
    public string BuiltInConfigDirectory => Path.Combine(RootDirectory, ResourcesDirectoryName, "configs");
    public string BuiltInProjectConfigPath => Path.Combine(BuiltInConfigDirectory, ProjectConfigFileName);
    public string BuiltInBootConfigDirectory => Path.Combine(BuiltInConfigDirectory, BootConfigDirectoryName);
    public string BuiltInScriptDirectory => Path.Combine(BuiltInConfigDirectory, ScriptDirectoryName);
    public string NativeDirectory => Path.Combine(RootDirectory, ResourcesDirectoryName, "native");

    public string DefaultApplicationDataDirectory { get; init; } = TestRootDirectory ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DOTRUST",
        "DiagnosticFlashTool");

    // 启动时先从固定位置读取入口，再定位上次选用的数据目录。
    public string ApplicationDataLocationFilePath => Path.Combine(DefaultApplicationDataDirectory, "data-location.json");

    // 仓储从这里读取当前目录。用户单独选择的项目文件或 BOOT 目录优先。
    public string? ConfigDirectoryOverride { get; set; }
    public string? ProjectConfigPathOverride { get; set; }
    public string? BootConfigDirectoryOverride { get; set; }

    public string ApplicationDataDirectory => ConfigDirectoryOverride ?? DefaultApplicationDataDirectory;
    public string SettingsFilePath => Path.Combine(ApplicationDataDirectory, "settings.json");
    public string ProjectConfigPath => ProjectConfigPathOverride ?? Path.Combine(ApplicationDataDirectory, ProjectConfigFileName);
    public string BootConfigDirectory => BootConfigDirectoryOverride ?? Path.Combine(ApplicationDataDirectory, BootConfigDirectoryName);
    public string ScriptDirectory => Path.Combine(ApplicationDataDirectory, ScriptDirectoryName);
}
