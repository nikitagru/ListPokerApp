using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ListPoker.Core.Model;
using ListPoker.Core.Services;
using ListPoker.Core.Statistics;
using ListPokerApp.Services;
using Microsoft.Extensions.Logging;

namespace ListPokerApp.ViewModels;

public sealed partial class PlayersViewModel(INavigationService navigation, IDialogService dialogs,
    GameLibrary games, PlayerDirectory directory, SettingsService settings, ILogger<PlayersViewModel> logger)
    : ViewModelBase
{
    private readonly PlayerStatisticsTable table = new();
    private ImmutableArray<PlayerStats> stats = [];
    private Player? editing;

    [ObservableProperty]
    public partial ImmutableArray<PlayerCountOption> Filters { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TableWidth))]
    public partial ImmutableArray<StatHeader> Headers { get; private set; } = [];

    public int TableWidth => 188 + Headers.Sum(h => h.Column.Width);

    [ObservableProperty]
    public partial StatHeader? NameHeader { get; private set; }

    [ObservableProperty]
    public partial ImmutableArray<PlayerRow> Rows { get; private set; } = [];

    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    public partial bool CanInteract { get; private set; } = true;

    public bool HasError => Error is not null;
    public bool IsRenaming => editing is not null;
    public string SaveTitle => IsRenaming ? "Сохранить" : "Добавить";
    public string NamePrompt => editing is null ? "Имя нового игрока" : $"Новое имя для «{editing.Name}»";
    public int? PlayerCount { get; private set; }

    partial void OnNameChanged(string? value) => Error = null;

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
        var snapshot = games.Games;
        Filters = PlayerCountOption.Build(snapshot, settings.Current.StatsPlayerCount);
        PlayerCount = Filters.Single(f => f.Selected).Count;
        stats = StatisticsCalculator.Calculate(snapshot, directory.Players, PlayerCount);
        UpdateTable();
    }

    private void UpdateTable()
    {
        var headers = table.Headers(PlayerCount.HasValue);
        NameHeader = headers[0];
        Headers = headers[1..];
        Rows = table.Rows(stats, Headers);
    }

    [RelayCommand]
    private void Sort(StatHeader header)
    {
        table.SortBy(header.Column);
        UpdateTable();
    }

    [RelayCommand]
    private async Task Filter(PlayerCountOption option)
    {
        if (!option.Available || !CanInteract) return;
        CanInteract = false;
        try
        {
            await settings.Update(s => s with { StatsPlayerCount = option.Count });
            Refresh();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось сохранить фильтр статистики");
            await dialogs.AlertAsync("Не удалось сохранить фильтр", "Попробуйте ещё раз.");
        }
        finally
        {
            CanInteract = true;
        }
    }

    [RelayCommand]
    private void Rename(Player player) => Edit(player);

    [RelayCommand]
    private void Cancel() => Edit(null);

    private void Edit(Player? player)
    {
        editing = player;
        Name = player?.Name;
        Error = null;
        OnPropertyChanged(nameof(IsRenaming));
        OnPropertyChanged(nameof(SaveTitle));
        OnPropertyChanged(nameof(NamePrompt));
    }

    [RelayCommand]
    private Task Save() => ChangePlayer(() => editing is null
        ? directory.Add(Name) : directory.Rename(editing.Id, Name));

    [RelayCommand]
    private async Task Delete(Player player)
    {
        if (await dialogs.ConfirmAsync($"Удалить игрока «{player.Name}»?", "Его статистика будет потеряна",
            "Удалить", "Отмена"))
        {
            await ChangePlayer(() => directory.Delete(player.Id), clearEditor: editing?.Id == player.Id);
        }
    }

    private async Task ChangePlayer(Func<Task<PlayerDirectoryResult<Player>>> change, bool clearEditor = true)
    {
        if (!CanInteract) return;
        CanInteract = false;
        try
        {
            var result = await change();
            if (!result.IsAccepted) Error = result.Message;
            else if (clearEditor) Edit(null);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось сохранить список игроков");
            Error = "Не удалось сохранить список игроков. Попробуйте ещё раз.";
        }
        finally
        {
            CanInteract = true;
        }
    }

    [RelayCommand]
    private Task OpenPlayer(Player player) => navigation.GoToPlayerGames(player.Id);

    [RelayCommand]
    private Task Back() => navigation.GoBack();
}
