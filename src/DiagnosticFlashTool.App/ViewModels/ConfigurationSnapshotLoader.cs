using System.IO;
using System.Text.Json;
using DiagnosticFlashTool.Core.Algorithms;
using DiagnosticFlashTool.Core.Can;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Firmware;
using DiagnosticFlashTool.Infrastructure.Configuration;

namespace DiagnosticFlashTool.App.ViewModels;

internal sealed class ConfigurationSnapshotLoader(bool isFlashProjectsBuild)
{
    internal ConfigurationSnapshot LoadConfiguration(AppConfigurationPaths paths, FirmwareLoader firmwareLoader,
        CancellationToken cancellationToken, bool requireProjectFile = false, bool requireBootDirectory = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var projects = new JsonProjectConfigRepository(paths).LoadAll(requireProjectFile);
        foreach (var project in projects)
        {
            if (project is null)
            {
                throw new JsonException("项目列表包含空条目。");
            }

            NormalizeProjectDefaults(project);
            if (isFlashProjectsBuild)
            {
                // 发布包中的 BOOT 按文件名定位，固件由操作人员选择。
                project.BootConfigFile = Path.GetFileName(project.BootConfigFile?.Trim()) ?? string.Empty;
                project.DriveFilePath = string.Empty;
                project.FlashFilePath = string.Empty;
            }
        }

        var bootRepository = new JsonBootConfigRepository(paths);
        var bootFiles = bootRepository.ListConfigFileNames(requireBootDirectory);
        var projectBootConfigs = ReadProjectFileStatuses(
            projects, bootRepository, firmwareLoader, cancellationToken);
        if (requireBootDirectory)
        {
            foreach (var (file, result) in projectBootConfigs)
            {
                // 缺失的引用由项目页面提示。绝对路径不随 BOOT 目录变更。
                if (!Path.IsPathRooted(file) && result.Error is { } error
                    && error is not FileNotFoundException)
                {
                    throw new InvalidDataException($"无法读取 BOOT 配置 {file}：{error.Message}", error);
                }
            }
        }

        var algorithms = ReadAlgorithms(paths.ScriptDirectory, cancellationToken);
        return new ConfigurationSnapshot(projects, bootFiles, algorithms, projectBootConfigs);
    }

    internal static List<AlgorithmConfigRow> ReadAlgorithms(string root, CancellationToken cancellationToken)
    {
        List<AlgorithmConfigRow> rows =
        [
            new(AlgorithmConfigRow.Security, Aes128SeedKeyAlgorithm.AlgorithmName, "DiagnosticFlashTool.Core")
        ];
        AddScripts(AlgorithmConfigRow.Security, "Security");
        AddScripts(AlgorithmConfigRow.Crc, "CRC");
        return rows;

        void AddScripts(string group, string subdirectory)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var directory = Path.Combine(root, subdirectory);
            if (!Directory.Exists(directory))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(directory, "*.lua").OrderBy(Path.GetFileName))
            {
                cancellationToken.ThrowIfCancellationRequested();
                rows.Add(new(group, Path.GetFileNameWithoutExtension(file), file, Path.GetRelativePath(root, file)));
            }
        }
    }

    internal static Dictionary<string, BootConfigReadResult> ReadProjectFileStatuses(
        IEnumerable<ProjectConfigEntry> projects, JsonBootConfigRepository bootRepository,
        FirmwareLoader firmwareLoader, CancellationToken cancellationToken)
    {
        var bootConfigs = new Dictionary<string, BootConfigReadResult>(StringComparer.OrdinalIgnoreCase);
        foreach (var project in projects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var reference = project.BootConfigFile?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(reference))
            {
                project.RefreshFirmwareFileStatuses(null, firmwareLoader, "项目未配置 BOOT 配置文件。");
                continue;
            }

            if (!bootConfigs.TryGetValue(reference, out var result))
            {
                try
                {
                    result = new BootConfigReadResult(bootRepository.Load(reference), null);
                }
                catch (Exception ex) when (IsConfigurationException(ex))
                {
                    result = new BootConfigReadResult(null, ex);
                }
                bootConfigs.Add(reference, result);
            }

            project.RefreshFirmwareFileStatuses(result.Config, firmwareLoader, result.Error?.Message);
        }
        return bootConfigs;
    }

    internal static bool IsConfigurationException(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or JsonException
            or InvalidDataException or ArgumentException or NotSupportedException;

    private static void NormalizeProjectDefaults(ProjectConfigEntry project)
    {
        project.CanProtocol = CanProtocolExtensions.Parse(project.CanProtocol).ToConfigValue();
    }
}

internal sealed record ConfigurationSnapshot(
    IReadOnlyList<ProjectConfigEntry> Projects,
    IReadOnlyList<string> BootFiles,
    IReadOnlyList<AlgorithmConfigRow> Algorithms,
    IReadOnlyDictionary<string, BootConfigReadResult> ProjectBootConfigs);

internal readonly record struct BootConfigReadResult(BootConfig? Config, Exception? Error);
