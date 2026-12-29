using System.IO;
using System.Text;

namespace DiagnosticFlashTool.App.Utilities;

internal static class LogFileExporter
{
    // 调用方先在 UI 线程固定记录范围，后台再格式化并写盘。取消或写入失败时保留原文件。
    public static Task WriteLinesAsync(string path, IEnumerable<string> lines, Encoding encoding, CancellationToken cancellationToken)
    {
        return Task.Run(async () =>
        {
            var temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
            try
            {
                await File.WriteAllLinesAsync(temporaryPath, lines, encoding, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporaryPath, path, overwrite: true);
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }, cancellationToken);
    }
}
