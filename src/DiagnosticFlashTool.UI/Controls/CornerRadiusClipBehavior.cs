using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DiagnosticFlashTool.UI.Controls;

/// <summary>Clips a control to the rounded outline of its outer border.</summary>
/// <remarks>
/// The clip follows changes to the control size. A template's root border also uses this radius
/// when the template leaves its corner radius at the default value.
/// </remarks>
public static class CornerRadiusClipBehavior
{
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.RegisterAttached(
        "CornerRadius",
        typeof(CornerRadius),
        typeof(CornerRadiusClipBehavior),
        new FrameworkPropertyMetadata(new CornerRadius(0), OnCornerRadiusChanged));

    public static void SetCornerRadius(DependencyObject element, CornerRadius value) =>
        element.SetValue(CornerRadiusProperty, value);

    public static CornerRadius GetCornerRadius(DependencyObject element) =>
        (CornerRadius)element.GetValue(CornerRadiusProperty);

    private static void OnCornerRadiusChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs args)
    {
        if (dependencyObject is not FrameworkElement element)
        {
            return;
        }

        element.Loaded -= Element_Loaded;
        element.SizeChanged -= Element_SizeChanged;

        var radius = (CornerRadius)args.NewValue;
        if (radius.TopLeft <= 0 && radius.TopRight <= 0 && radius.BottomRight <= 0 && radius.BottomLeft <= 0)
        {
            UpdateTemplateBorder(element, default);
            element.ClearValue(UIElement.ClipProperty);
            return;
        }

        element.Loaded += Element_Loaded;
        element.SizeChanged += Element_SizeChanged;
        UpdateClip(element);
    }

    private static void Element_Loaded(object sender, RoutedEventArgs args)
    {
        if (sender is FrameworkElement element)
        {
            UpdateClip(element);
        }
    }

    private static void Element_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (sender is FrameworkElement element)
        {
            UpdateClip(element);
        }
    }

    private static void UpdateClip(FrameworkElement element)
    {
        if (element.ActualWidth <= 0 || element.ActualHeight <= 0)
        {
            return;
        }

        var radius = GetCornerRadius(element);
        UpdateTemplateBorder(element, radius);
        var uniformRadius = Math.Max(
            Math.Max(radius.TopLeft, radius.TopRight),
            Math.Max(radius.BottomRight, radius.BottomLeft));
        var maxRadius = Math.Min(element.ActualWidth, element.ActualHeight) / 2;

        element.Clip = new RectangleGeometry(
            new Rect(0, 0, element.ActualWidth, element.ActualHeight),
            Math.Min(uniformRadius, maxRadius),
            Math.Min(uniformRadius, maxRadius));
    }

    private static void UpdateTemplateBorder(FrameworkElement element, CornerRadius radius)
    {
        // 只裁剪直角外框会切断表格四角的描边。模板已指定圆角时，保留它自己的资源或绑定。
        if (element is Control && VisualTreeHelper.GetChildrenCount(element) == 1
            && VisualTreeHelper.GetChild(element, 0) is Border border && border.TemplatedParent == element
            && border.CornerRadius != radius
            && DependencyPropertyHelper.GetValueSource(border, Border.CornerRadiusProperty).BaseValueSource == BaseValueSource.Default)
        {
            border.SetCurrentValue(Border.CornerRadiusProperty, radius);
        }
    }
}
