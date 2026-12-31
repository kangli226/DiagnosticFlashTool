using System.Windows.Input;

namespace DiagnosticFlashTool.App.ViewModels;

/// <summary>将可取消的异步操作封装为 WPF 命令。</summary>
/// <remarks>
/// 每次调用使用独立的取消令牌。执行期间阻止重入，结束时重新通知命令可执行状态。
/// </remarks>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<CancellationToken, Task> _execute;
    private readonly Func<bool>? _canExecute;
    private readonly Action<Exception>? _reportError;
    private CancellationTokenSource? _cts;
    private Task _completion = Task.CompletedTask;
    private bool _isRunning;

    public AsyncRelayCommand(Func<CancellationToken, Task> execute, Func<bool>? canExecute = null,
        Action<Exception>? reportError = null)
    {
        _execute = execute;
        _canExecute = canExecute;
        _reportError = reportError;
    }

    public event EventHandler? CanExecuteChanged;

    /// <summary>True while the handler is running.</summary>
    public bool IsRunning => _isRunning;

    public bool CanExecute(object? parameter) => !_isRunning && (_canExecute?.Invoke() ?? true);

    public void Execute(object? parameter)
    {
        if (CanExecute(parameter))
        {
            _ = ExecuteAsync();
        }
    }

    private async Task ExecuteAsync()
    {
        using var cts = new CancellationTokenSource();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _completion = completion.Task;
        _cts = cts;
        _isRunning = true;
        try
        {
            // 通知触发的关闭操作也必须能取消并等待本次执行。
            RaiseCanExecuteChanged();
            cts.Token.ThrowIfCancellationRequested();
            await _execute(cts.Token);
        }
        catch (OperationCanceledException)
        {
            // A cancelled operation is reported by the handler itself, not an error.
        }
        catch (Exception ex)
        {
            CommandErrorHandler.Report(ex, _reportError);
        }
        finally
        {
            _cts = null;
            _isRunning = false;
            try
            {
                RaiseCanExecuteChanged();
            }
            catch (Exception ex)
            {
                // ICommand 调用方无法等待任务，收尾通知的异常也要交给命令错误入口。
                CommandErrorHandler.Report(ex, _reportError);
            }
            finally
            {
                completion.SetResult();
            }
        }
    }

    /// <summary>
    /// Requests cancellation of the running handler. Does nothing when idle.
    /// </summary>
    public void Cancel()
    {
        try
        {
            _cts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The run completed between reading the field and cancelling it.
        }
        catch (AggregateException ex)
        {
            CommandErrorHandler.Report(ex, _reportError);
        }
    }

    internal Task CancelAndWaitAsync()
    {
        var completion = _completion;
        Cancel();
        return completion;
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
