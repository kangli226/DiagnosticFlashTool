using System.Windows;
using DiagnosticFlashTool.App.ViewModels;

namespace DiagnosticFlashTool.App.Views;

public sealed partial class ConfigurationMaintenanceDialog : Window
{
    private ConfigurationMaintenanceDialog(ConfigurationMaintenance operation)
    {
        InitializeComponent();
        bool restore = operation == ConfigurationMaintenance.Restore;
        Title = restore ? "恢复内置配置" : "清空运行配置";
        Message.Text = restore
            ? "将覆盖当前位置的同名项目配置、流程配置和算法脚本。请先备份需要保留的文件。"
            : "将删除当前项目配置文件和流程配置目录下的全部 JSON 文件。此操作无法撤销，请先备份。";
        ConfirmLabel.Text = restore ? "确认覆盖" : "确认清空";
        ContentRendered += (_, _) => CancelButton.Focus();
    }

    internal static bool Confirm(ConfigurationMaintenance operation)
    {
        var dialog = new ConfigurationMaintenanceDialog(operation) { Owner = WpfApplication.Current.MainWindow };
        return dialog.ShowDialog() == true;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
