using System.Runtime.InteropServices;
using System.Windows.Controls;
using System.Windows.Input;
using DiagnosticFlashTool.App.ViewModels;

namespace DiagnosticFlashTool.App.Views;

/// <summary>提供通用 UDS 调试操作与数据观察。</summary>
/// <remarks>
/// 同一页面可查看刷写进度、UDS 收发与原始 CAN 帧，也可手动发送 CAN 帧。
/// </remarks>
public partial class DeveloperOptionsView : UserControl
{
    public DeveloperOptionsView()
    {
        InitializeComponent();
    }

    private void CopyUdsData_CanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = UdsGrid.SelectedItem is FlashCommunicationRow;
        e.Handled = true;
    }

    private void CopyUdsData_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        e.Handled = true;
        if (UdsGrid.SelectedItem is not FlashCommunicationRow row)
        {
            return;
        }

        try
        {
            System.Windows.Clipboard.SetText(row.FullDataText);
        }
        catch (ExternalException ex)
        {
            CommandErrorHandler.Report(ex, (DataContext as DeveloperOptionsViewModel)?.Log.ReportError);
        }
    }
}
