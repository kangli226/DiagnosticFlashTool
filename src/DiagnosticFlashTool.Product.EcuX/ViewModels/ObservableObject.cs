using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DiagnosticFlashTool.Product.EcuX.ViewModels;

/// <summary>为 ECU-X 视图模型提供属性变更通知。</summary>
/// <remarks>
/// <c>SetProperty</c> 只在值变化时写回字段并触发通知，以便界面刷新对应绑定。
/// </remarks>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
