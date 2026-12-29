using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DiagnosticFlashTool.UI.Controls;

/// <summary>在只读路径旁提供打开位置和更改路径操作。</summary>
/// <remarks>
/// 主按钮绑定 <c>PrimaryCommand</c>。下拉菜单使用 <c>ChangeCommand</c>，容器可分别设置两处文案。
/// </remarks>
public partial class PathActionSplitButton : UserControl
{
    public static readonly DependencyProperty DisplayTextProperty = DependencyProperty.Register(
        nameof(DisplayText), typeof(string), typeof(PathActionSplitButton));

    public static readonly DependencyProperty FullPathProperty = DependencyProperty.Register(
        nameof(FullPath), typeof(string), typeof(PathActionSplitButton));

    public static readonly DependencyProperty PathBorderStyleProperty = DependencyProperty.Register(
        nameof(PathBorderStyle), typeof(Style), typeof(PathActionSplitButton));

    public static readonly DependencyProperty PathTextStyleProperty = DependencyProperty.Register(
        nameof(PathTextStyle), typeof(Style), typeof(PathActionSplitButton));

    public static readonly DependencyProperty PrimaryCommandProperty = DependencyProperty.Register(
        nameof(PrimaryCommand),
        typeof(ICommand),
        typeof(PathActionSplitButton));

    public static readonly DependencyProperty PrimaryLabelProperty = DependencyProperty.Register(
        nameof(PrimaryLabel),
        typeof(string),
        typeof(PathActionSplitButton),
        new PropertyMetadata("打开位置"));

    public static readonly DependencyProperty ChangeCommandProperty = DependencyProperty.Register(
        nameof(ChangeCommand),
        typeof(ICommand),
        typeof(PathActionSplitButton),
        new PropertyMetadata(null, OnChangeCommandChanged));

    public static readonly DependencyProperty ChangeLabelProperty = DependencyProperty.Register(
        nameof(ChangeLabel),
        typeof(string),
        typeof(PathActionSplitButton),
        new PropertyMetadata("更改路径…"));

    public PathActionSplitButton()
    {
        InitializeComponent();
        ChangeMenu.CustomPopupPlacementCallback = PlaceChangeMenu;
        RefreshChangeAvailability();
    }

    /// <summary>目录路径或文件名，可包含状态提示。</summary>
    public string? DisplayText
    {
        get => (string?)GetValue(DisplayTextProperty);
        set => SetValue(DisplayTextProperty, value);
    }

    /// <summary>悬停时显示的完整路径，不包含正文中的状态提示。</summary>
    public string? FullPath
    {
        get => (string?)GetValue(FullPathProperty);
        set => SetValue(FullPathProperty, value);
    }

    public Style? PathBorderStyle
    {
        get => (Style?)GetValue(PathBorderStyleProperty);
        set => SetValue(PathBorderStyleProperty, value);
    }

    public Style? PathTextStyle
    {
        get => (Style?)GetValue(PathTextStyleProperty);
        set => SetValue(PathTextStyleProperty, value);
    }

    public ICommand? PrimaryCommand
    {
        get => (ICommand?)GetValue(PrimaryCommandProperty);
        set => SetValue(PrimaryCommandProperty, value);
    }

    public string PrimaryLabel
    {
        get => (string)GetValue(PrimaryLabelProperty);
        set => SetValue(PrimaryLabelProperty, value);
    }

    public ICommand? ChangeCommand
    {
        get => (ICommand?)GetValue(ChangeCommandProperty);
        set => SetValue(ChangeCommandProperty, value);
    }

    public string ChangeLabel
    {
        get => (string)GetValue(ChangeLabelProperty);
        set => SetValue(ChangeLabelProperty, value);
    }

    private static void OnChangeCommandChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var control = (PathActionSplitButton)sender;
        if (args.OldValue is ICommand previous)
        {
            CanExecuteChangedEventManager.RemoveHandler(previous, control.ChangeAvailabilityChanged);
        }
        if (args.NewValue is ICommand current)
        {
            CanExecuteChangedEventManager.AddHandler(current, control.ChangeAvailabilityChanged);
        }
        control.RefreshChangeAvailability();
    }

    private void ChangeAvailabilityChanged(object? sender, EventArgs args) => RefreshChangeAvailability();

    private void RefreshChangeAvailability() => ChangeMenuButton.IsEnabled = ChangeCommand?.CanExecute(null) == true;

    private void OnChangeMenuButtonClick(object sender, RoutedEventArgs e)
    {
        ChangeMenu.PlacementTarget = ContextMenuService.GetPlacementTarget(ChangeMenuButton);
        ChangeMenu.IsOpen = true;
        e.Handled = true;
    }

    private CustomPopupPlacement[] PlaceChangeMenu(Size popupSize, Size targetSize, Point _)
    {
        // WPF 按屏幕像素计算候选位置，间距随按钮所在屏幕的 DPI 缩放。
        var gap = 4 * VisualTreeHelper.GetDpi(this).DpiScaleY;
        var left = targetSize.Width - popupSize.Width;
        return
        [
            new(new Point(left, targetSize.Height + gap), PopupPrimaryAxis.Horizontal),
            new(new Point(left, -popupSize.Height - gap), PopupPrimaryAxis.Horizontal)
        ];
    }
}
