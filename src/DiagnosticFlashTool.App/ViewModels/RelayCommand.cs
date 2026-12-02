using System.Windows.Input;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>将同步操作封装为 WPF 命令。</summary>
/// <remarks>
/// 执行前先检查可执行条件。处理程序抛出的异常交由 <c>CommandErrorHandler</c> 报告。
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

    public void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        try
        {
            _execute();
        }
        catch (Exception ex)
        {
            CommandErrorHandler.Report(ex);
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
