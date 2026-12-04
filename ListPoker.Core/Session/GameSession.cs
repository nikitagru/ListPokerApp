using System.Collections.Immutable;
using System.Globalization;
using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;

namespace ListPoker.Core.Session;

/// <summary>Ввод в активную раздачу и история действий за время работы с таблицей.</summary>
public sealed class GameSession
{
    private readonly TimeProvider time;
    private readonly UndoHistory history = new();

    public GameSession(Game game, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        Game = game;
        Summary = GameCalculator.Calculate(game);
        this.time = time;
    }

    public Game Game { get; private set; }
    public GameSummary Summary { get; private set; }
    public bool CanUndo => history.CanUndo;
    public bool CanRedo => history.CanRedo;

    public event EventHandler<GameChangedEventArgs>? Changed;

    public InputResult SetBid(int round, int player, int? value)
    {
        var cell = new CellRef(round, player, CellKind.Bid);
        if (ValidateCell(cell) is { } rejection)
        {
            return rejection;
        }

        var current = Game.Rounds[round];
        if (value < 0 || value > current.Cards)
        {
            return InputResult.Rejected(
                string.Create(CultureInfo.InvariantCulture, $"Заказ должен быть от 0 до {current.Cards}"), [cell]);
        }

        if (value is not null && player == current.DealerIndex)
        {
            var missing = MissingBids(round, current, exceptPlayer: player);
            if (missing.Length > 0)
            {
                return InputResult.Rejected("Раздающий заказывает после остальных игроков", missing);
            }

            if (value == BidRules.ForbiddenDealerBid(current))
            {
                var message = value == 0 ? "Пас запрещён"
                    : string.Create(CultureInfo.InvariantCulture, $"Нельзя заказать {value}");
                return InputResult.Rejected(message, [cell]);
            }
        }

        return Commit(Game.WithEntry(round, player, entry => entry with { Bid = value }));
    }

    public InputResult SetTricks(int round, int player, int? value)
    {
        var cell = new CellRef(round, player, CellKind.Tricks);
        if (ValidateCell(cell) is { } rejection)
        {
            return rejection;
        }

        var current = Game.Rounds[round];
        var missing = MissingBids(round, current);
        if (missing.Length > 0)
        {
            return InputResult.Rejected("Сначала введите все заказы", missing);
        }

        var bidError = Summary.Rounds[round].Errors.FirstOrDefault(error => error.Kind == RowErrorKind.BidSumEqualsCards);
        if (bidError is not null)
        {
            return InputResult.Rejected(bidError.Message, bidError.Culprits);
        }

        if (value < 0 || value > current.Cards)
        {
            return InputResult.Rejected(
                string.Create(CultureInfo.InvariantCulture, $"Взятки должны быть от 0 до {current.Cards}"), [cell]);
        }

        var updated = current.WithEntry(player, entry => entry with { Tricks = value });
        if (updated.Entries.All(entry => entry.Tricks.HasValue) &&
            updated.Entries.Sum(entry => entry.Tricks) == updated.Cards)
        {
            updated = updated with { Closed = true };
        }

        var game = Game.WithRound(round, _ => updated);
        if (updated.Closed && round == game.Rounds.Length - 1)
        {
            game = game with { FinishedAt = time.GetLocalNow() };
        }

        return Commit(game);
    }

    public InputResult ToggleDark(int round, int player)
    {
        var cell = new CellRef(round, player, CellKind.Bid);
        if (ValidateCell(cell) is { } rejection)
        {
            return rejection;
        }

        var check = BidRules.CanToggleDark(Game.Rounds[round], player);
        if (check.Message is { } message)
        {
            return InputResult.Rejected(message, [cell]);
        }

        return Commit(Game.WithEntry(round, player, entry => entry with { Dark = !entry.Dark }));
    }

    public void Undo()
    {
        if (history.Undo(Game) is { } previous)
        {
            Publish(previous, GameCalculator.Calculate(previous));
        }
    }

    public void Redo()
    {
        if (history.Redo(Game) is { } next)
        {
            Publish(next, GameCalculator.Calculate(next));
        }
    }

    private InputResult? ValidateCell(CellRef cell)
    {
        if (Summary.ActiveRoundIndex != cell.Round)
        {
            return InputResult.Rejected("Ввод доступен только в активной раздаче", []);
        }

        if (cell.Player < 0 || cell.Player >= Game.Rounds[cell.Round].Entries.Length)
        {
            return InputResult.Rejected("В раздаче нет такого игрока", []);
        }

        return null;
    }

    private static ImmutableArray<CellRef> MissingBids(int round, Round current, int? exceptPlayer = null) =>
        [.. Enumerable.Range(0, current.Entries.Length)
            .Where(player => player != exceptPlayer && current.Entries[player].Bid is null)
            .Select(player => new CellRef(round, player, CellKind.Bid))];

    private InputResult Commit(Game game)
    {
        var summary = GameCalculator.Calculate(game);
        history.Record(Game);
        Publish(game, summary);
        return InputResult.Accepted;
    }

    private void Publish(Game game, GameSummary summary)
    {
        var args = new GameChangedEventArgs(Game, game, Summary, summary, isCommitted: true);
        Game = game;
        Summary = summary;
        Changed?.Invoke(this, args);
    }
}
