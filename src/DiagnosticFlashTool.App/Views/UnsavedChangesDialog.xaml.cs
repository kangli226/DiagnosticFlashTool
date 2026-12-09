using System.ComponentModel;
using System.Windows;
using DiagnosticFlashTool.App.ViewModels;

namespace DiagnosticFlashTool.App.Views;

/// <summary>询问如何处理尚未保存的配置修改。</summary>
/// <remarks>
/// 调用方通过 <c>Choice</c> 区分保存、放弃或取消。使用标题栏关闭或 Alt+F4 会返回取消。
/// </remarks>
public sealed partial class UnsavedChangesDialog : Window
{
    internal UnsavedChangesChoice Choice { get; private set; } = UnsavedChangesChoice.Cancel;

    internal static UnsavedChangesChoice Prompt(string configName, string action) =>
        Prompt(configName, action, WpfApplication.Current?.MainWindow);

    internal static UnsavedChangesChoice Prompt(string configName, string action, Window? owner)
    {
        var dialog = new UnsavedChangesDialog(configName, action);
        if (owner is { IsVisible: true })
        {
            dialog.Owner = owner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        _ = dialog.ShowDialog();
        return dialog.Choice;
    }

    public UnsavedChangesDialog(string configName, string action)
    {
        InitializeComponent();
        PromptTextBlock.Text = $"配置“{configName}”存在未保存的修改。{action}前是否保存？";

        ContentRendered += (_, _) => SaveButton.Focus();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        Choice = UnsavedChangesChoice.Save;
        DialogResult = true;
    }

    private void Discard_Click(object sender, RoutedEventArgs e)
    {
        Choice = UnsavedChangesChoice.Discard;
        DialogResult = false;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Choice = UnsavedChangesChoice.Cancel;
        Close();
    }

    // 标题栏关闭、Alt+F4 等所有关闭路径都必须落到“取消”，不得把默认值之外的结果交给宿主。
    protected override void OnClosing(CancelEventArgs e)
    {
        if (DialogResult is null)
        {
            Choice = UnsavedChangesChoice.Cancel;
        }

        base.OnClosing(e);
    }
}
