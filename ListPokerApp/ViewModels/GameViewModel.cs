using Microsoft.Extensions.Logging;
using CommunityToolkit.Mvvm.Input;
using ListPoker.Core.Model;
using ListPoker.Core.Services;
using ListPoker.Core.Session;
using ListPoker.Core.Table;
using ListPokerApp.Services;

namespace ListPokerApp.ViewModels;

public sealed partial class GameViewModel(INavigationService navigation, GameLibrary games,
    GameSaver saver, SettingsService settings, TimeProvider time, ILogger<GameViewModel> logger)
    : ViewModelBase, IQueryAttributable
{
    private GameSession? session;
    private TableInput? input;
    public CellRef? Focus => input?.Focus;
    public NumberEntry? NumberEntry => input?.NumberEntry;
    public TableState? TableState { get; private set; }
    public string HintText { get; private set; } = "";
    public string TopBarText => session is null ? "" : HintBuilder.TopBar(session);
    public bool CanUndo => session?.CanUndo == true;
    public bool CanRedo => session?.CanRedo == true;
    public bool IsSaveFailed => saver.LastError is not null;
    public int Scale { get; private set; } = settings.Scale;
    public bool IsGameMissing => session is null;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue(NavigationRoutes.GameIdParameter, out var value)) return;
        if (session is not null) session.Changed -= OnGameChanged;

        session = Guid.TryParse(value?.ToString(), out var id) && games.Get(id) is { } game
            ? new GameSession(game, time) : null;
        input = session is null ? null : new TableInput(session);
        if (session is not null) session.Changed += OnGameChanged;
        Refresh();
    }

    public void Activate()
    {
        saver.LastErrorChanged += OnSaveErrorChanged;
        OnPropertyChanged(nameof(IsSaveFailed));
    }

    public void Deactivate() => saver.LastErrorChanged -= OnSaveErrorChanged;

    private void OnSaveErrorChanged(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => OnPropertyChanged(nameof(IsSaveFailed)));

    private void OnGameChanged(object? sender, GameChangedEventArgs e)
    {
        if (e.IsCommitted) games.Update(e.NewGame);
        // Снимок строим в конце команды, когда известен новый фокус и результат ввода.
    }

    private void Refresh()
    {
        var pending = NumberEntry?.PendingValue;
        TableState = session is null ? null : TableStateBuilder.Build(session, Focus, pending, input?.Result);
        HintText = session is null ? "" : HintBuilder.Build(session, Focus, pending, input?.Result);
        OnPropertyChanged(string.Empty);
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => HandleKey(new(InputKey.Z, KeyModifiers.Ctrl));

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => HandleKey(new(InputKey.Y, KeyModifiers.Ctrl));

    [RelayCommand]
    private void HandleKey(KeyInput key)
    {
        if (key.Ctrl)
        {
            switch (key.Key)
            {
                case InputKey.Plus: ZoomInCommand.Execute(null); return;
                case InputKey.Minus: ZoomOutCommand.Execute(null); return;
                case InputKey.Digit0: ResetScaleCommand.Execute(null); return;
                case InputKey.E: return; // Экспорт подключается в секции 8.
            }
        }
        input?.Handle(key);
        Refresh();
    }

    public void BeginEdit(CellRef cell)
    {
        if (session?.CanBeginEdit(cell.Round) != true) return;
        session.BeginEdit(cell.Round);
        input?.Select(cell);
        Refresh();
    }

    public void ApplyEdit()
    {
        input?.ApplyEdit();
        Refresh();
    }

    public void Select(CellRef cell, bool toggleDark = false)
    {
        if (input is null || !input.Select(cell)) return;
        if (toggleDark) input.Handle(new(InputKey.Space));
        Refresh();
    }

    [RelayCommand]
    private void ZoomIn() => Zoom(1);

    [RelayCommand]
    private void ZoomOut() => Zoom(-1);

    [RelayCommand]
    private void ResetScale() => SetScale(Settings.DefaultScale);

    public void Zoom(int steps) => SetScale(Scale + steps * Settings.ScaleStep);

    private void SetScale(int scale)
    {
        scale = Math.Clamp(scale, Settings.MinScale, Settings.MaxScale);
        if (scale == Scale) return;
        Scale = scale;
        OnPropertyChanged(nameof(Scale));
        _ = SaveScaleAsync(scale);
    }

    private async Task SaveScaleAsync(int scale)
    {
        try
        {
            await settings.Update(current => current with { TableScale = scale });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Не удалось сохранить масштаб таблицы");
        }
    }

    [RelayCommand]
    private Task BackToGames() => navigation.GoToStart();

    [RelayCommand]
    private Task Players() => navigation.GoToPlayers();
}
