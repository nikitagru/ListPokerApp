using System.Collections.Immutable;
using System.Globalization;
using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;

namespace ListPoker.Core.Session;

/// <summary>Ввод, правка раздач и история действий за время работы с таблицей.</summary>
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
    public RowEdit? Edit { get; private set; }
    public bool CanUndo => Edit is null && history.CanUndo;
    public bool CanRedo => Edit is null && history.CanRedo;
    public bool CanFinishEarly => Edit is null && Summary.Status == GameStatus.InProgress && Summary.ClosedRoundCount > 0;
    public bool CanResume => Edit is null && Summary.Status == GameStatus.FinishedEarly;

    public event EventHandler<GameChangedEventArgs>? Changed;

    public InputResult SetBid(int round, int player, int? value)
    {
        var cell = new CellRef(round, player, CellKind.Bid);
        if (ValidateCell(cell) is { } rejection)
        {
            return rejection;
        }

        var current = Edit?.Draft ?? Game.Rounds[round];
        if (value < 0 || value > current.Cards)
        {
            return InputResult.Rejected(
                string.Create(CultureInfo.InvariantCulture, $"Заказ должен быть от 0 до {current.Cards}"), [cell]);
        }

        if (Edit is { } edit)
        {
            return PublishDraft(edit with { Draft = current.WithEntry(player, entry => entry with { Bid = value }) });
        }

        if (value is not null && player == current.DealerIndex)
        {
            var missing = MissingCells(round, current, CellKind.Bid, exceptPlayer: player);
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

        var current = Edit?.Draft ?? Game.Rounds[round];
        if (Edit is null)
        {
            var missing = MissingCells(round, current, CellKind.Bid);
            if (missing.Length > 0)
            {
                return InputResult.Rejected("Сначала введите все заказы", missing);
            }

            var bidError = Summary.Rounds[round].Errors.FirstOrDefault(error => error.Kind == RowErrorKind.BidSumEqualsCards);
            if (bidError is not null)
            {
                return InputResult.Rejected(bidError.Message, bidError.Culprits);
            }
        }

        if (value < 0 || value > current.Cards)
        {
            return InputResult.Rejected(
                string.Create(CultureInfo.InvariantCulture, $"Взятки должны быть от 0 до {current.Cards}"), [cell]);
        }

        var updated = current.WithEntry(player, entry => entry with { Tricks = value });
        if (Edit is { } edit)
        {
            return PublishDraft(edit with { Draft = updated });
        }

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

        var current = Edit?.Draft ?? Game.Rounds[round];
        var check = BidRules.CanToggleDark(current, player, editing: Edit is not null);
        if (check.Message is { } message)
        {
            return InputResult.Rejected(message, [cell]);
        }

        var updated = current.WithEntry(player, entry => entry with { Dark = !entry.Dark });
        return Edit is { } edit
            ? PublishDraft(edit with { Draft = updated })
            : Commit(Game.WithRound(round, _ => updated));
    }

    public bool CanBeginEdit(int round) =>
        Edit is null && round >= 0 && round < Game.Rounds.Length && Game.Rounds[round].Closed;

    public InputResult BeginEdit(int round)
    {
        if (Edit is not null)
        {
            return InputResult.Rejected("Сначала примените или отмените правку", []);
        }

        return CanBeginEdit(round)
            ? PublishDraft(new RowEdit(round, Game.Rounds[round]))
            : InputResult.Rejected("Править можно только закрытую раздачу", []);
    }

    public InputResult ApplyEdit()
    {
        if (Edit is not { } edit)
        {
            return InputResult.Rejected("Нет раздачи на правке", []);
        }

        var errors = Summary.Rounds[edit.RoundIndex].Errors;
        var missingBids = MissingCells(edit.RoundIndex, edit.Draft, CellKind.Bid);
        var missingTricks = MissingCells(edit.RoundIndex, edit.Draft, CellKind.Tricks);
        if (!errors.IsEmpty || !missingBids.IsEmpty || !missingTricks.IsEmpty)
        {
            var messages = new List<string>();
            if (!missingBids.IsEmpty)
            {
                messages.Add("Введите все заказы");
            }

            if (!missingTricks.IsEmpty)
            {
                messages.Add("Введите все взятки");
            }

            messages.AddRange(errors.Select(error => error.Message));
            return InputResult.Rejected(
                string.Join(". ", messages),
                [.. missingBids, .. missingTricks, .. errors.SelectMany(error => error.Culprits)]);
        }

        return Commit(Game.WithRound(edit.RoundIndex, _ => edit.Draft));
    }

    public void CancelEdit()
    {
        if (Edit is not null)
        {
            Publish(Game, GameCalculator.Calculate(Game), isCommitted: false);
        }
    }

    public InputResult FinishEarly()
    {
        if (Edit is not null)
        {
            return InputResult.Rejected("Сначала примените или отмените правку", []);
        }

        if (Summary.Status != GameStatus.InProgress)
        {
            return InputResult.Rejected("Игра уже завершена", []);
        }

        return CanFinishEarly
            ? Commit(Game with { FinishedEarly = true, FinishedAt = time.GetLocalNow() })
            : InputResult.Rejected("Сначала закройте хотя бы одну раздачу", []);
    }

    public InputResult Resume()
    {
        if (Edit is not null)
        {
            return InputResult.Rejected("Сначала примените или отмените правку", []);
        }

        return CanResume
            ? Commit(Game with { FinishedEarly = false, FinishedAt = null })
            : InputResult.Rejected("Продолжить можно только досрочно завершённую игру", []);
    }

    public void Undo()
    {
        if (CanUndo && history.Undo(Game) is { } previous)
        {
            Publish(previous, GameCalculator.Calculate(previous));
        }
    }

    public void Redo()
    {
        if (CanRedo && history.Redo(Game) is { } next)
        {
            Publish(next, GameCalculator.Calculate(next));
        }
    }

    private InputResult? ValidateCell(CellRef cell)
    {
        var editableRound = Edit?.RoundIndex ?? Summary.ActiveRoundIndex;
        if (editableRound != cell.Round)
        {
            var message = Edit is null
                ? "Ввод доступен только в активной раздаче"
                : "Сначала примените или отмените правку";
            return InputResult.Rejected(message, []);
        }

        if (cell.Player < 0 || cell.Player >= Game.Rounds[cell.Round].Entries.Length)
        {
            return InputResult.Rejected("В раздаче нет такого игрока", []);
        }

        return null;
    }

    private static ImmutableArray<CellRef> MissingCells(int round, Round current, CellKind kind, int? exceptPlayer = null) =>
        [.. Enumerable.Range(0, current.Entries.Length)
            .Where(player => player != exceptPlayer &&
                (kind == CellKind.Bid ? current.Entries[player].Bid : current.Entries[player].Tricks) is null)
            .Select(player => new CellRef(round, player, kind))];

    private InputResult PublishDraft(RowEdit edit)
    {
        var preview = Game.WithRound(edit.RoundIndex, _ => edit.Draft);
        Publish(Game, GameCalculator.Calculate(preview, edit.RoundIndex), edit, isCommitted: false);
        return InputResult.Accepted;
    }

    private InputResult Commit(Game game)
    {
        var summary = GameCalculator.Calculate(game);
        history.Record(Game);
        Publish(game, summary);
        return InputResult.Accepted;
    }

    private void Publish(Game game, GameSummary summary, RowEdit? edit = null, bool isCommitted = true)
    {
        var args = new GameChangedEventArgs(Game, game, Summary, summary, isCommitted);
        Game = game;
        Summary = summary;
        Edit = edit;
        Changed?.Invoke(this, args);
    }
}
