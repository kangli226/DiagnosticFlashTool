using System.Windows;
using System.Windows.Controls;

namespace DiagnosticFlashTool.UI.Controls;

/// <summary>显示前缀与十六进制文本输入框组成的可复用控件。</summary>
public sealed partial class HexInputBox : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text),
        typeof(string),
        typeof(HexInputBox),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty PrefixTextProperty = DependencyProperty.Register(
        nameof(PrefixText),
        typeof(string),
        typeof(HexInputBox),
        new PropertyMetadata("0x"));

    public HexInputBox()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets the editable hexadecimal text without its displayed prefix.</summary>
    public string Text
    {
        get => (string?)GetValue(TextProperty) ?? string.Empty;
        set => SetValue(TextProperty, value);
    }

    /// <summary>Gets or sets the text displayed before the editable value.</summary>
    public string PrefixText
    {
        get => (string?)GetValue(PrefixTextProperty) ?? string.Empty;
        set => SetValue(PrefixTextProperty, value);
    }
}
