using System.Collections.Immutable;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;
using ListPoker.Core.Services;
using ListPokerApp.Services;
using Microsoft.Extensions.Logging;

namespace ListPokerApp.ViewModels;

public sealed partial class NewGameViewModel : ViewModelBase
{
    private readonly INavigationService navigation;
    private readonly PlayerDirectory players;
    private readonly GameLibrary games;
    private readonly ILogger<NewGameViewModel> logger;
    private readonly ObservableCollection<NewGameSeatViewModel> seats = [];
    private ImmutableArray<NewGameError> errors = [];
    private NewGameSeatViewModel? firstDealer;
    private NewGameSeatViewModel? suggestionSeat;
    private Guid? createdGameId;

    public NewGameViewModel(INavigationService navigation, PlayerDirectory players, GameLibrary games,
        ILogger<NewGameViewModel> logger)
    {
        this.navigation = navigation;
        this.players = players;
        this.games = games;
        this.logger = logger;
        Seats = new(seats);
        for (var index = 0; index < Game.MinPlayers; index++)
        {
            seats.Add(new(this));
        }

        RefreshSeats();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(CancelCommand))]
    public partial bool IsSaving { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSaveError))]
    public partial string? SaveError { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDealerMessage))]
    public partial string? DealerMessage { get; private set; }

    public ReadOnlyObservableCollection<NewGameSeatViewModel> Seats { get; }
    public bool HasSaveError => SaveError is not null;
    public bool HasDealerMessage => DealerMessage is not null;
    public bool CanEdit => !IsSaving && createdGameId is null;
    public bool CanAddSeat => seats.Count < Game.MaxPlayers;
    public string Summary
    {
        get
        {
            var count = seats.Count;
            var rounds = RoundPlanner.RoundCount(count);
            var playerLabel = count <= 4 ? "игрока" : "игроков";
            var roundLabel = rounds % 10 is >= 2 and <= 4 ? "раздачи" : "раздач";
            return $"{count} {playerLabel} · максимум {RoundPlanner.MaxCards(count)} карт · {rounds} {roundLabel}";
        }
    }

    internal void OnSeatNameChanged(NewGameSeatViewModel seat)
    {
        if (ReferenceEquals(seat, firstDealer) && !seat.HasName)
        {
            SetFirstDealer(null);
        }
        else
        {
            Validate();
        }

        ShowSuggestions(seat);
    }

    public void ShowSuggestions(NewGameSeatViewModel seat)
    {
        if (!CanEdit)
        {
            return;
        }

        if (!ReferenceEquals(seat, suggestionSeat))
        {
            CloseSuggestions();
            suggestionSeat = seat;
        }

        var excluded = seats.Where(other => !ReferenceEquals(other, seat))
            .Select(other => other.Name?.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var filter = seat.Name?.Trim() ?? string.Empty;
        seat.Suggestions = [.. players.Players
            .Where(player => !excluded.Contains(player.Name) && player.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderBy(player => player.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public void CloseSuggestions()
    {
        if (suggestionSeat is { } seat)
        {
            suggestionSeat = null;
            seat.Suggestions = [];
        }
    }

    public void ChooseSuggestion(NewGameSeatViewModel seat, Player player)
    {
        seat.Name = player.Name;
        CloseSuggestions();
    }

    public void ChooseDealer(NewGameSeatViewModel seat)
    {
        if (seat.HasName && !ReferenceEquals(seat, firstDealer))
        {
            CloseSuggestions();
            SetFirstDealer(seat);
        }
    }

    public bool IsLastSeat(NewGameSeatViewModel seat) => ReferenceEquals(seats[^1], seat);

    [RelayCommand]
    private void ToggleSuggestions(NewGameSeatViewModel seat)
    {
        if (ReferenceEquals(seat, suggestionSeat) && seat.HasSuggestions)
        {
            CloseSuggestions();
        }
        else
        {
            ShowSuggestions(seat);
        }
    }

    [RelayCommand]
    private void AddSeat()
    {
        if (!CanAddSeat)
        {
            return;
        }

        CloseSuggestions();
        seats.Add(new(this));
        RefreshSeats();
    }

    [RelayCommand]
    private void RemoveSeat(NewGameSeatViewModel seat)
    {
        if (seats.Count <= Game.MinPlayers)
        {
            return;
        }

        CloseSuggestions();
        if (ReferenceEquals(seat, firstDealer))
        {
            SetFirstDealer(null);
        }

        seats.Remove(seat);
        RefreshSeats();
    }

    [RelayCommand]
    private void MoveSeatUp(NewGameSeatViewModel seat) => MoveSeat(seat, -1);

    [RelayCommand]
    private void MoveSeatDown(NewGameSeatViewModel seat) => MoveSeat(seat, 1);

    private void MoveSeat(NewGameSeatViewModel seat, int offset)
    {
        var index = seats.IndexOf(seat);
        var destination = index + offset;
        if (index >= 0 && destination >= 0 && destination < seats.Count)
        {
            CloseSuggestions();
            seats.Move(index, destination);
            RefreshSeats();
        }
    }

    private void RefreshSeats()
    {
        for (var index = 0; index < seats.Count; index++)
        {
            var seat = seats[index];
            seat.Number = index + 1;
            seat.CanMoveDown = index < seats.Count - 1;
            seat.CanRemove = seats.Count > Game.MinPlayers;
        }

        OnPropertyChanged(nameof(CanAddSeat));
        OnPropertyChanged(nameof(Summary));
        Validate();
    }

    private void SetFirstDealer(NewGameSeatViewModel? seat)
    {
        var previousDealer = firstDealer;
        firstDealer = seat;
        if (previousDealer is not null)
        {
            previousDealer.IsDealer = false;
        }

        if (seat is not null)
        {
            seat.IsDealer = true;
        }

        Validate();
    }

    private int? DealerIndex => firstDealer is null ? null : seats.IndexOf(firstDealer);

    private void Validate()
    {
        errors = NewGameValidator.Validate(seats.Select(seat => seat.Name).ToArray(), DealerIndex);
        for (var index = 0; index < seats.Count; index++)
        {
            var seat = seats[index];
            seat.Error = seat.NameEdited ? errors.FirstOrDefault(error => error.SeatIndex == index)?.Message : null;
        }

        DealerMessage = errors.Any(error => error.SeatIndex.HasValue)
            ? null
            : errors.FirstOrDefault(error => error.SeatIndex is null)?.Message;
        StartCommand.NotifyCanExecuteChanged();
    }

    private bool CanStart() => !IsSaving && errors.IsEmpty;
    private bool CanCancel() => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task Start()
    {
        if (!CanStart())
        {
            return;
        }

        CloseSuggestions();
        IsSaving = true;
        SaveError = null;
        try
        {
            if (createdGameId is null)
            {
                var dealer = seats.IndexOf(firstDealer!);
                var result = await players.EnsurePlayers(seats.Select(seat => seat.Name).ToArray());
                if (!result.IsAccepted)
                {
                    SaveError = result.Message;
                    return;
                }

                createdGameId = games.Create(result.Value, dealer).Id;
            }

            await navigation.GoToGame(createdGameId.Value);
        }
        catch (Exception error)
        {
            logger.LogError(error, "Не удалось начать игру");
            SaveError = createdGameId is null
                ? "Не удалось создать игру. Попробуйте ещё раз."
                : "Игра создана. Не удалось открыть таблицу. Попробуйте ещё раз.";
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private Task Cancel() => navigation.GoToStart();
}
