using System.Windows.Input;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>将同步操作封装为 WPF 命令。</summary>
/// <remarks>
/// 执行前先检查可执行条件。执行异常由创建命令时提供的回调报告。
/// </remarks>
public sealed class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;
    private readonly Action<Exception>? _reportError;

    public RelayCommand(Action execute, Func<bool>? canExecute = null, Action<Exception>? reportError = null)
    {
        _execute = execute;
        _canExecute = canExecute;
        _reportError = reportError;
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
            CommandErrorHandler.Report(ex, _reportError);
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
