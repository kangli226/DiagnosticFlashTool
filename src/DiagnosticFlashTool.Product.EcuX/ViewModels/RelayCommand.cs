using System.Windows.Input;

namespace DiagnosticFlashTool.Product.EcuX.ViewModels;

/// <summary>将 ECU-X 的同步操作封装为 WPF 命令。</summary>
/// <remarks>
/// WPF 根据 <c>CanExecute</c> 启用或禁用入口。代码直接调用 <c>Execute</c> 时应先检查该条件。
/// </remarks>
public sealed class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => _execute();

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
