using System.IO;

namespace DiagnosticFlashTool.App.Utilities;

/// <summary>提取界面显示用的文件名。</summary>
/// <remarks>
/// 空路径返回空文本。路径无法解析或末尾没有文件名时，原路径可作为显示文本。
/// </remarks>
public static class FilePathDisplayFormatter
{
    public static string GetFileName(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        try
        {
            var fileName = Path.GetFileName(path);
            return string.IsNullOrWhiteSpace(fileName) ? path : fileName;
        }
        catch
        {
            return path;
        }
    }
}
