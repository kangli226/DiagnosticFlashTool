using System.IO;
using DiagnosticFlashTool.Core.Firmware;

namespace DiagnosticFlashTool.App.ViewModels;

internal static class ProjectFirmwareValidator
{
    internal static (ProjectFlashFirmware Row, FirmwareImage? Image)[] CheckProjectFirmware(
        IReadOnlyList<ProjectFlashFirmware> files, FirmwareLoader firmwareLoader, CancellationToken cancellationToken)
    {
        return files.Select(file =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!file.HasFile)
            {
                return (MissingProjectFirmware(file), (FirmwareImage?)null);
            }

            try
            {
                if (!File.Exists(file.FilePath))
                {
                    throw new FileNotFoundException("文件不存在，请重新选择。", file.FilePath);
                }
                var image = firmwareLoader.Load(file.FilePath, file.Kind);
                if (image.Length == 0)
                {
                    throw new InvalidDataException("文件没有可刷写的数据。");
                }
                return (file with
                {
                    StatusKind = DiagnosticStatusKind.Success,
                    StatusText = "已校验",
                    StatusDetail = $"0x{image.StartAddress:X8} · {image.Length:N0} 字节"
                }, image);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
                or ArgumentException or FormatException or OverflowException or NotSupportedException)
            {
                return (file with
                {
                    StatusKind = DiagnosticStatusKind.Error,
                    StatusText = "文件无效",
                    StatusDetail = ex.Message
                }, (FirmwareImage?)null);
            }
        }).ToArray();
    }

    internal static ProjectFlashFirmware MissingProjectFirmware(ProjectFlashFirmware file) => file with
    {
        StatusKind = DiagnosticStatusKind.Warning,
        StatusText = "必选",
        StatusDetail = "请选择固件文件。"
    };
}
