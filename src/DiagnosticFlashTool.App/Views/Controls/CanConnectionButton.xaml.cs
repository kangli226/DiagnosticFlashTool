using System.Windows;

namespace DiagnosticFlashTool.App.Views.Controls;

public partial class CanConnectionButton : UserControl
{
    public static readonly DependencyProperty IsToolbarActionProperty = DependencyProperty.Register(
        nameof(IsToolbarAction),
        typeof(bool),
        typeof(CanConnectionButton),
        new PropertyMetadata(false));

    public CanConnectionButton()
    {
        InitializeComponent();
    }

    /// <summary>Gets or sets whether the connection action uses toolbar sizing.</summary>
    public bool IsToolbarAction
    {
        get => (bool)GetValue(IsToolbarActionProperty);
        set => SetValue(IsToolbarActionProperty, value);
    }
}
