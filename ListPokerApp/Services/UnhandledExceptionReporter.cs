using Microsoft.Extensions.Logging;

namespace ListPokerApp.Services;

internal sealed class UnhandledExceptionReporter : IDisposable
{
    private readonly IDialogService dialogs;
    private readonly ILogger<UnhandledExceptionReporter> logger;
    private int dialogPending;

    public UnhandledExceptionReporter(IDialogService dialogs, ILogger<UnhandledExceptionReporter> logger)
    {
        this.dialogs = dialogs;
        this.logger = logger;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    public void Report(string source, Exception error)
    {
        logger.LogError(error, "Необработанное исключение ({Source})", source);
        if (Interlocked.Exchange(ref dialogPending, 1) != 0)
        {
            return;
        }

        try
        {
            MainThread.BeginInvokeOnMainThread(() => _ = ShowDialogAsync());
        }
        catch (Exception dispatchError)
        {
            Interlocked.Exchange(ref dialogPending, 0);
            logger.LogWarning(dispatchError, "Не удалось открыть диалог ошибки");
        }
    }

    public void Dispose()
    {
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs args) =>
        Report("AppDomain", args.ExceptionObject as Exception ?? new Exception(args.ExceptionObject.ToString()));

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
    {
        args.SetObserved();
        Report("TaskScheduler", args.Exception);
    }

    private async Task ShowDialogAsync()
    {
        try
        {
            await dialogs.AlertAsync("Ошибка приложения", "Произошла непредвиденная ошибка. Подробности записаны в журнал.");
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Не удалось показать диалог ошибки");
        }
        finally
        {
            Interlocked.Exchange(ref dialogPending, 0);
        }
    }
}
