using System.Windows;

namespace DiagnosticFlashTool.App.Views.Controls;

/// <summary>为 Fluent 按钮提供业务状态对应的局部画刷。</summary>
/// <remarks>
/// 设置 <c>StateResources</c> 时在该按钮内合并资源字典。切换状态后会替换之前应用的字典。
/// </remarks>
public static class FluentButtonAssist
{
    public static readonly DependencyProperty StateResourcesProperty = DependencyProperty.RegisterAttached(
        "StateResources",
        typeof(ResourceDictionary),
        typeof(FluentButtonAssist),
        new PropertyMetadata(null, OnStateResourcesChanged));

    public static ResourceDictionary? GetStateResources(DependencyObject element) =>
        (ResourceDictionary?)element.GetValue(StateResourcesProperty);

    public static void SetStateResources(DependencyObject element, ResourceDictionary? value) =>
        element.SetValue(StateResourcesProperty, value);

    private static void OnStateResourcesChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs eventArgs)
    {
        if (dependencyObject is not FrameworkElement element)
        {
            return;
        }

        if (eventArgs.OldValue is ResourceDictionary previous)
        {
            element.Resources.MergedDictionaries.Remove(previous);
        }

        if (eventArgs.NewValue is ResourceDictionary current)
        {
            element.Resources.MergedDictionaries.Add(current);
        }
    }
}
