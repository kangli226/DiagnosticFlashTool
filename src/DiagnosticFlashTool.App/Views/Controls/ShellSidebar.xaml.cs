using System.Windows;
using DiagnosticFlashTool.App.ViewModels;

namespace DiagnosticFlashTool.App.Views.Controls;

/// <summary>从主窗口继承 <see cref="MainViewModel"/>，显示工具分组和刷写项目导航。</summary>
public sealed partial class ShellSidebar : UserControl
{
    public ShellSidebar()
    {
        InitializeComponent();
    }

    private void ShellNavigationPage_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { DataContext: ShellNavigationItemViewModel { IsSelected: false } page })
        {
            // Checked 同时覆盖鼠标、方向键和辅助功能触发；业务选择由同一个命令处理。
            page.NavigateCommand.Execute(null);
        }
    }
}
