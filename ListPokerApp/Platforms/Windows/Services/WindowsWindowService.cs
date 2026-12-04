using ListPoker.Core.Services;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Windowing;

namespace ListPokerApp.Services;

/// <summary>Ожидание автосохранения при закрытии окна Windows.</summary>
internal sealed class WindowsWindowService(
    GameSaver saver, IDialogService dialogs, ILogger<WindowsWindowService> logger) : IWindowService
{
    public void Attach(Window window)
    {
        window.HandlerChanged += OnHandlerChanged;
        OnHandlerChanged(window, EventArgs.Empty);

        void OnHandlerChanged(object? sender, EventArgs args)
        {
            if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
            {
                window.HandlerChanged -= OnHandlerChanged;
                AttachClosingHandler(nativeWindow);
            }
        }
    }

    private void AttachClosingHandler(Microsoft.UI.Xaml.Window window)
    {
        var closing = false;
        var allowClose = false;
        window.AppWindow.Closing += OnClosing;

        async void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            if (allowClose)
            {
                return;
            }

            args.Cancel = true;
            if (closing)
            {
                return;
            }

            closing = true;
            try
            {
                // Сначала возвращаем управление WinUI, чтобы отмена закрытия вступила в силу.
                await Task.Yield();
                var flush = saver.FlushAsync();
                while (true)
                {
                    await flush;
                    var remaining = saver.FlushAsync();
                    if (ReferenceEquals(flush, remaining) || remaining.IsCompletedSuccessfully)
                    {
                        break;
                    }

                    flush = remaining;
                }

                if (saver.LastError is { } error)
                {
                    logger.LogWarning(error, "При закрытии окна остались несохранённые изменения");
                    if (!await dialogs.ConfirmAsync(
                        "Игра не сохранена", "Закрыть приложение без сохранения последних изменений?", "Закрыть", "Отмена"))
                    {
                        return;
                    }
                }

                allowClose = true;
                window.Close();
            }
            catch (Exception error)
            {
                logger.LogError(error, "Не удалось завершить сохранение при закрытии окна");
                try
                {
                    await dialogs.AlertAsync("Ошибка сохранения", "Не удалось сохранить данные при закрытии окна.");
                }
                catch (Exception dialogError)
                {
                    logger.LogWarning(dialogError, "Не удалось показать диалог сохранения");
                }
            }
            finally
            {
                allowClose = false;
                closing = false;
            }
        }
    }
}
