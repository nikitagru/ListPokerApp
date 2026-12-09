using CommunityToolkit.Mvvm.Input;
using ListPoker.Core.Services;
using ListPoker.Core.Session;
using ListPoker.Core.Table;
using ListPokerApp.Services;

namespace ListPokerApp.ViewModels;

public sealed partial class GameViewModel(INavigationService navigation, GameLibrary games,
    SettingsService settings, TimeProvider time) : ViewModelBase, IQueryAttributable
{
    public TableState? TableState { get; private set; }
    public int Scale => settings.Scale;
    public bool IsGameMissing => TableState is null;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue(NavigationRoutes.GameIdParameter, out var value))
        {
            return;
        }

        TableState = Guid.TryParse(value?.ToString(), out var id) && games.Get(id) is { } game
            ? TableStateBuilder.Build(new GameSession(game, time), InputRoute.Initial(game))
            : null;
        OnPropertyChanged(nameof(TableState));
        OnPropertyChanged(nameof(IsGameMissing));
        OnPropertyChanged(nameof(Scale));
    }

    [RelayCommand]
    private Task BackToGames() => navigation.GoToStart();

    [RelayCommand]
    private Task Players() => navigation.GoToPlayers();
}
