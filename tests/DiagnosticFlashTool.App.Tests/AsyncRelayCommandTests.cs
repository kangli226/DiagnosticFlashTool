using DiagnosticFlashTool.App.ViewModels;
using Xunit;

namespace DiagnosticFlashTool.App.Tests;

public sealed class AsyncRelayCommandTests
{
    [Fact]
    public async Task Execute_BlocksReentryAndWaitsForCancelledHandlerToFinish()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var errors = new List<Exception>();
        var states = new List<bool>();
        var runs = 0;
        var token = CancellationToken.None;
        var command = new AsyncRelayCommand(async cancellationToken =>
        {
            runs++;
            token = cancellationToken;
            await release.Task;
            cancellationToken.ThrowIfCancellationRequested();
        }, reportError: errors.Add);
        command.CanExecuteChanged += (_, _) => states.Add(command.CanExecute(null));

        command.Execute(null);
        Assert.True(command.IsRunning);
        command.Execute(null);
        Assert.Equal(1, runs);
        var closing = command.CancelAndWaitAsync();
        Assert.True(token.IsCancellationRequested);
        Assert.False(closing.IsCompleted);

        release.SetResult();
        await closing.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(command.IsRunning);
        Assert.Equal([false, true], states);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task Execute_CanCancelDuringFirstNotificationBeforeStartingHandler()
    {
        var started = false;
        Task? closing = null;
        var command = new AsyncRelayCommand(_ =>
        {
            started = true;
            return Task.CompletedTask;
        });
        command.CanExecuteChanged += (_, _) =>
        {
            if (command.IsRunning)
            {
                closing = command.CancelAndWaitAsync();
            }
        };

        command.Execute(null);

        Assert.NotNull(closing);
        await closing.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(started);
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public async Task Execute_ReportsFinalNotificationFailureAndCompletesWait()
    {
        var failure = new InvalidOperationException("命令状态通知失败");
        var errors = new List<Exception>();
        var command = new AsyncRelayCommand(_ => Task.CompletedTask, reportError: errors.Add);
        command.CanExecuteChanged += (_, _) =>
        {
            if (!command.IsRunning)
            {
                throw failure;
            }
        };

        command.Execute(null);
        await command.CancelAndWaitAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Same(failure, Assert.Single(errors));
        Assert.True(command.CanExecute(null));
    }

    [Fact]
    public void Execute_ReportsFailureAndAllowsNextRun()
    {
        var failure = new InvalidOperationException("命令执行失败");
        var errors = new List<Exception>();
        var enabled = false;
        var command = new AsyncRelayCommand(_ => Task.FromException(failure), () => enabled, errors.Add);

        command.Execute(null);
        Assert.Empty(errors);
        enabled = true;
        command.Execute(null);
        Assert.Same(failure, Assert.Single(errors));
        Assert.False(command.IsRunning);
        Assert.True(command.CanExecute(null));
    }
}
