using System.Diagnostics;

namespace DiagnosticFlashTool.App.ViewModels;

internal static class CommandErrorHandler
{
    public static void Report(Exception exception, Action<Exception>? handler = null)
    {
        if (handler is null)
        {
            Debug.WriteLine($"Unhandled command exception: {exception}");
            return;
        }

        try
        {
            handler(exception);
        }
        catch (Exception handlerException)
        {
            // Reporting must never itself become a crash source.
            Debug.WriteLine($"Command error handler failed: {handlerException}");
        }
    }
}
