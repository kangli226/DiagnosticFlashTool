using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>为视图模型提供属性变更通知。</summary>
/// <remarks>
/// <c>SetProperty</c> 在值变化时写回并通知绑定。需要刷新关联属性时可显式调用 <c>OnPropertyChanged</c>。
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
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
