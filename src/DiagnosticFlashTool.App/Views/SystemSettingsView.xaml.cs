using System.Windows;
using System.Windows.Input;
using DiagnosticFlashTool.App.ViewModels;

namespace DiagnosticFlashTool.App.Views;

/// <summary>打开设置页时定位到其他页面指定的设置卡片。</summary>
public sealed partial class SystemSettingsView : UserControl
{
    public SystemSettingsView()
    {
        InitializeComponent();
    }

    private void Settings_Loaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SystemSettingsViewModel settings)
        {
            return;
        }

        var card = settings.SelectedSection switch
        {
            SettingsSection.CanAdapter => AdapterCard,
            SettingsSection.Configuration => ConfigurationCard,
            SettingsSection.Log => LogCard,
            _ => GeneralCard
        };

        // 快捷入口直接聚焦表单首个可用字段，跳过标题栏操作。
        if (card != GeneralCard && card.Content is UIElement form)
        {
            form.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
        card.BringIntoView();
    }
}
