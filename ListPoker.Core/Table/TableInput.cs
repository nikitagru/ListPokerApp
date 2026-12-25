using ListPoker.Core.Model;
using ListPoker.Core.Session;

namespace ListPoker.Core.Table;

/// <summary>Фокус и незаконченный ввод живут только до закрытия таблицы.</summary>
public sealed class TableInput(GameSession session)
{
    public CellRef? Focus { get; private set; } = InputRoute.Initial(session.Game);
    public NumberEntry NumberEntry { get; } = new();
    public InputResult? Result { get; private set; }

    private int? EditableRound => session.Edit?.RoundIndex ?? session.Summary.ActiveRoundIndex;

    public bool Select(CellRef cell)
    {
        if (cell.Round != EditableRound || cell.Player < 0 || cell.Player >= session.Game.Players.Length)
        {
            return false;
        }
        MoveTo(cell);
        return true;
    }

    private void MoveTo(CellRef? cell)
    {
        NumberEntry.Reset();
        Result = null;
        Focus = cell;
    }

    public void Handle(KeyInput input)
    {
        if (input.Ctrl)
        {
            if (input.Key == InputKey.Z && session.CanUndo)
                session.Undo();
            else if (input.Key == InputKey.Y && session.CanRedo)
                session.Redo();
            else
                return;

            MoveTo(InputRoute.Initial(session.Game));
            return;
        }

        if (Focus is not { } cell) return;
        var game = session.Game;
        var edit = session.Edit;
        Result = null;
        switch (input.Key)
        {
            case InputKey.Left or InputKey.Right or InputKey.Up or InputKey.Down:
                MoveTo(InputRoute.Move(game, cell, input.Key, edit));
                break;
            case InputKey.Tab when input.Shift:
                MoveTo(InputRoute.Previous(game, cell, edit) ?? cell);
                break;
            case InputKey.Enter or InputKey.Tab:
                if (edit is not null && input.Key == InputKey.Enter)
                {
                    ApplyEdit();
                }
                else if (NumberEntry.Enter().Value is { } pending)
                {
                    SetValue(cell, pending);
                }
                else if (edit is null && cell.Round == EditableRound && cell.Kind == CellKind.Tricks &&
                    InputRoute.SuggestedTricks(game.Rounds[cell.Round]) is { } suggestion &&
                    suggestion.Player == cell.Player)
                {
                    SetValue(cell, suggestion.Value);
                }
                else
                {
                    MoveTo(InputRoute.Next(game, cell, edit) ?? cell);
                }
                break;
            case InputKey.Space when cell.Kind == CellKind.Bid:
                NumberEntry.Reset();
                Result = session.ToggleDark(cell.Round, cell.Player);
                break;
            case InputKey.Backspace or InputKey.Delete:
                if (!NumberEntry.Backspace()) SetValue(cell, null);
                break;
            case InputKey.F2 when session.CanBeginEdit(cell.Round):
                NumberEntry.Reset();
                Result = session.BeginEdit(cell.Round);
                break;
            case InputKey.Escape:
                if (edit is not null)
                {
                    session.CancelEdit();
                    MoveTo(InputRoute.Initial(game));
                }
                else
                {
                    NumberEntry.Reset();
                }
                break;
            case >= InputKey.Digit0 and <= InputKey.Digit9:
                var cards = game.Rounds[cell.Round].Cards;
                if (cell.Round != EditableRound)
                {
                    Result = InputResult.Rejected("Ввод доступен только в активной раздаче", []);
                    break;
                }
                var entry = NumberEntry.Digit(input.Key - InputKey.Digit0, cards);
                if (entry.Outcome == NumberEntryOutcome.Commit)
                    SetValue(cell, entry.Value);
                else if (entry.Outcome == NumberEntryOutcome.Reject)
                    Result = InputResult.Rejected($"Введите число от 0 до {cards}", [cell]);
                break;
        }
    }

    private void SetValue(CellRef cell, int? value)
    {
        Result = cell.Kind == CellKind.Bid
            ? session.SetBid(cell.Round, cell.Player, value)
            : session.SetTricks(cell.Round, cell.Player, value);
        if (Result.IsAccepted && value.HasValue)
        {
            Focus = InputRoute.Next(session.Game, cell, session.Edit) ?? cell;
        }
    }

    public void ApplyEdit()
    {
        if (session.Edit is null) return;
        if (Focus is { } cell && NumberEntry.Enter().Value is { } pending)
        {
            SetValue(cell, pending);
            if (Result is { IsAccepted: false }) return;
        }
        Result = session.ApplyEdit();
        if (Result.IsAccepted) MoveTo(InputRoute.Initial(session.Game));
    }
}
