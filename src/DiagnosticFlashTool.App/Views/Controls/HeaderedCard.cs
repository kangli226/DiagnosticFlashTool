using System.Windows;
using System.Windows.Controls;

namespace DiagnosticFlashTool.App.Views.Controls;

/// <summary>为页面提供带标题和操作区的卡片容器。</summary>
/// <remarks>
/// 正文区域通过 <c>BodyPadding</c> 控制内边距，标题区可单独指定高度、间距和分隔线。
/// </remarks>
public sealed class HeaderedCard : HeaderedContentControl
{
    public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(
        nameof(Actions),
        typeof(object),
        typeof(HeaderedCard),
        new PropertyMetadata(null));

    public static readonly DependencyProperty HeaderHeightProperty = DependencyProperty.Register(
        nameof(HeaderHeight),
        typeof(GridLength),
        typeof(HeaderedCard),
        new PropertyMetadata(new GridLength(44)));

    public static readonly DependencyProperty HeaderTopInsetProperty = DependencyProperty.Register(
        nameof(HeaderTopInset),
        typeof(GridLength),
        typeof(HeaderedCard),
        new PropertyMetadata(new GridLength(0)));

    public static readonly DependencyProperty HeaderPaddingProperty = DependencyProperty.Register(
        nameof(HeaderPadding),
        typeof(Thickness),
        typeof(HeaderedCard),
        new PropertyMetadata(new Thickness(16, 0, 16, 0)));

    public static readonly DependencyProperty ShowHeaderDividerProperty = DependencyProperty.Register(
        nameof(ShowHeaderDivider),
        typeof(bool),
        typeof(HeaderedCard),
        new PropertyMetadata(false));

    public static readonly DependencyProperty BodyPaddingProperty = DependencyProperty.Register(
        nameof(BodyPadding),
        typeof(Thickness),
        typeof(HeaderedCard),
        new PropertyMetadata(new Thickness(16, 0, 16, 16)));

    public object? Actions
    {
        get => GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    public GridLength HeaderHeight
    {
        get => (GridLength)GetValue(HeaderHeightProperty);
        set => SetValue(HeaderHeightProperty, value);
    }

    public GridLength HeaderTopInset
    {
        get => (GridLength)GetValue(HeaderTopInsetProperty);
        set => SetValue(HeaderTopInsetProperty, value);
    }

    public Thickness HeaderPadding
    {
        get => (Thickness)GetValue(HeaderPaddingProperty);
        set => SetValue(HeaderPaddingProperty, value);
    }

    public bool ShowHeaderDivider
    {
        get => (bool)GetValue(ShowHeaderDividerProperty);
        set => SetValue(ShowHeaderDividerProperty, value);
    }

    /// <summary>
    /// Gets or sets the spacing around the card body. Use this property instead
    /// of the inherited Padding property so the header and body remain independent.
    /// </summary>
    public Thickness BodyPadding
    {
        get => (Thickness)GetValue(BodyPaddingProperty);
        set => SetValue(BodyPaddingProperty, value);
    }
}
