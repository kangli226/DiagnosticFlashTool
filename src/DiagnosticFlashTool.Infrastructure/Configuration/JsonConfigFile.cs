namespace DiagnosticFlashTool.Infrastructure.Configuration;

internal static class JsonConfigFile
{
    // 与目标文件放在同一目录，确保替换时只提交已经完整写入的内容。
    internal static void Write(string path, string json, bool replaceExisting)
    {
        var temporary = path + $".{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, json);
            if (replaceExisting)
            {
                File.Replace(temporary, path, null);
            }
            else
            {
                File.Move(temporary, path);
            }
        }
        catch
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 保留导致保存失败的原始异常。
            }
            throw;
        }
    }
}
