using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ListPoker.Core.Model;
using ListPoker.Core.Services;
using ListPokerApp.Services;
using Microsoft.Extensions.Logging;

namespace ListPokerApp.ViewModels;

public sealed partial class StartViewModel(
    INavigationService navigation,
    IDialogService dialogs,
    GameLibrary games,
    PlayerDirectory players,
    SettingsService settings,
    IWindowService windowService,
    ILogger<StartViewModel> logger) : ViewModelBase
{
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    public partial bool IsReady { get; private set; }

    [ObservableProperty]
    public partial bool CanRetry { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadMessage))]
    public partial string? LoadMessage { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGames))]
    public partial ImmutableArray<GameListItem> Games { get; private set; } = [];

    [ObservableProperty]
    public partial bool HasUnfinishedGame { get; private set; }

    public bool HasLoadMessage => LoadMessage is not null;
    public bool HasGames => !Games.IsEmpty;

    public void StartObservingGames()
    {
        games.GamesChanged += OnGamesChanged;
        if (IsReady)
        {
            RefreshGames();
        }
    }

    public void StopObservingGames() => games.GamesChanged -= OnGamesChanged;

    private void OnGamesChanged(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (IsReady)
        {
            RefreshGames();
        }
    });

    private void RefreshGames()
    {
        var entries = games.Games;
        var items = entries.Select(entry => GameListItem.Build(entry.Game, entry.Summary)).ToImmutableArray();
        if (!Games.AsSpan().SequenceEqual(items.AsSpan()))
        {
            Games = items;
        }

        HasUnfinishedGame = entries.Any(entry => entry.Summary.Status == GameStatus.InProgress);
    }

    [RelayCommand]
    private async Task Load()
    {
        if (IsReady)
        {
            return;
        }

        IsLoading = true;
        CanRetry = false;
        LoadMessage = null;
        try
        {
            await Task.WhenAll(games.LoadAsync(), players.LoadAsync(), settings.LoadAsync());
            windowService.Restore();
            if (games.UnreadableCount > 0)
            {
                LoadMessage = $"Не удалось прочитать {games.UnreadableCount} игр";
                logger.LogWarning("Не удалось прочитать {UnreadableCount} игр", games.UnreadableCount);
            }

            RefreshGames();
            logger.LogInformation("Данные приложения загружены");
            IsReady = true;
        }
        catch (Exception error)
        {
            logger.LogError(error, "Не удалось загрузить данные приложения");
            LoadMessage = "Не удалось загрузить данные";
            CanRetry = true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private Task NewGame() => navigation.GoToNewGame();

    [RelayCommand]
    private Task Continue() => !DeleteCommand.IsRunning && games.LastUnfinished is { } game
        ? navigation.GoToGame(game.Id)
        : Task.CompletedTask;

    [RelayCommand]
    private Task Players() => navigation.GoToPlayers();

    [RelayCommand]
    private Task Open(GameListItem? game) => !DeleteCommand.IsRunning && game is not null && games.Get(game.Id) is not null
        ? navigation.GoToGame(game.Id)
        : Task.CompletedTask;

    [RelayCommand]
    private async Task Delete(GameListItem? game)
    {
        if (game is null ||
            !await dialogs.ConfirmAsync("Удалить игру?", $"{game.Date}\n{game.Players}", "Удалить", "Отмена"))
        {
            return;
        }

        try
        {
            await games.Delete(game.Id);
        }
        catch (Exception error)
        {
            logger.LogError(error, "Не удалось удалить игру {GameId}", game.Id);
            await dialogs.AlertAsync("Не удалось удалить игру", "Попробуйте ещё раз.");
        }
    }

#if DEBUG
    [RelayCommand]
    private Task OpenPrototype() => navigation.GoToPrototype();
#endif
}
