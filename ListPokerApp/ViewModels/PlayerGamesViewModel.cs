using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ListPoker.Core.Rules;
using ListPoker.Core.Services;
using ListPoker.Core.Statistics;
using ListPokerApp.Services;

namespace ListPokerApp.ViewModels;

public sealed record PlayerGameRow(Guid Id, string Date, string Opponents, int Place, string Score);

public sealed partial class PlayerGamesViewModel(INavigationService navigation, GameLibrary games,
    PlayerDirectory directory, SettingsService settings) : ViewModelBase, IQueryAttributable
{
    public Guid PlayerId { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = "";

    [ObservableProperty]
    public partial string FilterText { get; private set; } = "";

    [ObservableProperty]
    public partial ImmutableArray<PlayerGameRow> Rows { get; private set; } = [];

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue(NavigationRoutes.PlayerIdParameter, out var value)) return;
        PlayerId = Guid.TryParse(value?.ToString(), out var id) ? id : Guid.Empty;
        Refresh();
    }

    public void Activate()
    {
        games.GamesChanged += OnChanged;
        directory.PlayersChanged += OnChanged;
        Refresh();
    }

    public void Deactivate()
    {
        games.GamesChanged -= OnChanged;
        directory.PlayersChanged -= OnChanged;
    }

    private void OnChanged(object? sender, EventArgs e) => MainThread.BeginInvokeOnMainThread(Refresh);

    private void Refresh()
    {
        var player = directory.Players.FirstOrDefault(p => p.Id == PlayerId);
        Title = player is null ? "Игрок не найден" : $"Игры · {player.Name}";
        var snapshot = games.Games;
        var count = PlayerCountOption.Build(snapshot, settings.Current.StatsPlayerCount).Single(f => f.Selected).Count;
        FilterText = count switch
        {
            null => "Все завершённые игры",
            3 or 4 => $"На {count} игрока",
            _ => $"На {count} игроков",
        };
        Rows = player is null ? [] : [.. StatisticsCalculator.PlayerGames(snapshot, PlayerId, count)
            .Select(g => new PlayerGameRow(g.GameId, g.CreatedAt.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture),
                string.Join(", ", g.Opponents), g.Place, ScoreFormat.Number(g.Score)))];
    }

    [RelayCommand]
    private Task OpenGame(PlayerGameRow row) => games.Get(row.Id) is null
        ? Task.CompletedTask : navigation.GoToGame(row.Id);

    [RelayCommand]
    private Task Back() => navigation.GoBack();
}
