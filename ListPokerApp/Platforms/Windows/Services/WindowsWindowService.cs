using ListPoker.Core.Model;
using ListPoker.Core.Services;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Windowing;

namespace ListPokerApp.Services;

/// <summary>Границы окна в физических пикселях и ожидание автосохранения при закрытии.</summary>
internal sealed class WindowsWindowService(
    GameSaver saver, SettingsService settings, IDialogService dialogs, ILogger<WindowsWindowService> logger) : IWindowService
{
    private AppWindow? appWindow;
    private WindowBounds? bounds;

    public void Attach(Window window)
    {
        window.HandlerChanged += OnHandlerChanged;
        OnHandlerChanged(window, EventArgs.Empty);

        void OnHandlerChanged(object? sender, EventArgs args)
        {
            if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
            {
                window.HandlerChanged -= OnHandlerChanged;
                appWindow = nativeWindow.AppWindow;
                if (appWindow.Presenter is OverlappedPresenter presenter)
                {
                    presenter.PreferredMinimumWidth = WindowBounds.MinWidth;
                    presenter.PreferredMinimumHeight = WindowBounds.MinHeight;
                }
                AttachClosingHandler(nativeWindow);
            }
        }
    }

    public void Restore()
    {
        if (bounds != null || appWindow?.Presenter is not OverlappedPresenter presenter) return;

        try
        {
            var initial = WindowBounds.Restore(settings.Current.Window, WorkAreas());
            if (presenter.State != OverlappedPresenterState.Restored) presenter.Restore();
            appWindow.MoveAndResize(new(initial.X, initial.Y, initial.Width, initial.Height));
            if (initial.Maximized) presenter.Maximize();
            bounds = initial;
            appWindow.Changed += OnWindowChanged;
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Не удалось восстановить положение окна");
        }
    }

    private static List<System.Drawing.Rectangle> WorkAreas()
    {
        static System.Drawing.Rectangle WorkArea(DisplayArea display)
        {
            var r = display.WorkArea;
            return new(r.X, r.Y, r.Width, r.Height);
        }

        var areas = new List<System.Drawing.Rectangle> { WorkArea(DisplayArea.Primary) };
        // WinRT-коллекция FindAll поддерживает индексацию, но GetEnumerator может бросить InvalidCastException.
        var displays = DisplayArea.FindAll();
        for (var i = 0; i < displays.Count; i++)
        {
            var display = displays[i];
            if (!display.IsPrimary) areas.Add(WorkArea(display));
        }
        return areas;
    }

    private void OnWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (sender.Presenter is not OverlappedPresenter presenter || bounds == null) return;
        // При сворачивании Windows может переместить окно за пределы рабочего стола.
        if (presenter.State == OverlappedPresenterState.Maximized)
            bounds = bounds with { Maximized = true };
        else if (presenter.State == OverlappedPresenterState.Restored)
            bounds = new(sender.Position.X, sender.Position.Y, sender.Size.Width, sender.Size.Height, false);
    }

    private async Task SaveWindowAsync()
    {
        if (bounds is not { } current) return;
        try
        {
            await settings.Update(value => value with { Window = current });
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Не удалось сохранить положение окна");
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
                await SaveWindowAsync();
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
