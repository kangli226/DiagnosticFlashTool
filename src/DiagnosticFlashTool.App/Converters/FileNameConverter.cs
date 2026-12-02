using System.Globalization;
using System.Windows.Data;
using DiagnosticFlashTool.App.Utilities;

namespace DiagnosticFlashTool.App.Converters;

/// <summary>将路径绑定值转换为界面显示的文件名。</summary>
/// <remarks>
/// 空路径或非字符串值显示为空文本。转换结果用于单向展示。
/// </remarks>
public sealed class FileNameConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => FilePathDisplayFormatter.GetFileName(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => System.Windows.Data.Binding.DoNothing;
}
