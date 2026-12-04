using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;

namespace ListPoker.Core.Session;

/// <summary>Маршрут ввода и перемещение фокуса по таблице.</summary>
public static class InputRoute
{
    public static CellRef? Initial(Game game, RowEdit? edit = null)
    {
        return Next(game, null, edit) ??
            (LastClosedRound(game) is { } round ? new CellRef(round, 0, CellKind.Bid) : null);
    }

    public static CellRef? Next(Game game, CellRef? current, RowEdit? edit = null) =>
        Navigate(game, current, edit, backwards: false);

    public static CellRef? Previous(Game game, CellRef? current, RowEdit? edit = null) =>
        Navigate(game, current, edit, backwards: true);

    /// <summary>Номер игрока в полном порядке заказов, начиная с 1.</summary>
    public static int QueueNumber(Round round, int player)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(player);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(player, round.Entries.Length);
        return BidRules.BidOrder(round).IndexOf(player) + 1;
    }

    /// <summary>Остаток для единственной незаполненной ячейки взяток, если он допустим.</summary>
    public static (int Player, int Value)? SuggestedTricks(Round round)
    {
        int? missingPlayer = null;
        var remainder = round.Cards;
        for (var player = 0; player < round.Entries.Length; player++)
        {
            if (round.Entries[player].Tricks is { } tricks)
            {
                remainder -= tricks;
            }
            else if (missingPlayer.HasValue)
            {
                return null;
            }
            else
            {
                missingPlayer = player;
            }
        }

        return missingPlayer is { } index && remainder >= 0 && remainder <= round.Cards
            ? (index, remainder)
            : null;
    }

    /// <summary>Соседняя ячейка «З» или «В» в направлении стрелки. На границе фокус остаётся на месте.</summary>
    public static CellRef? Move(Game game, CellRef? current, InputKey direction, RowEdit? edit = null)
    {
        if (direction is not (InputKey.Left or InputKey.Right or InputKey.Up or InputKey.Down))
        {
            return current;
        }

        if (current is not { } cell || edit is { } draft && cell.Round != draft.RoundIndex)
        {
            return Initial(game, edit);
        }

        var target = direction switch
        {
            InputKey.Left when cell.Kind == CellKind.Tricks => cell with { Kind = CellKind.Bid },
            InputKey.Left => cell with { Player = cell.Player - 1, Kind = CellKind.Tricks },
            InputKey.Right when cell.Kind == CellKind.Bid => cell with { Kind = CellKind.Tricks },
            InputKey.Right => cell with { Player = cell.Player + 1, Kind = CellKind.Bid },
            InputKey.Up => cell with { Round = cell.Round - 1 },
            InputKey.Down => cell with { Round = cell.Round + 1 },
            _ => cell,
        };

        return target.Player >= 0 && target.Player < game.Players.Length &&
            target.Round >= 0 && target.Round < game.Rounds.Length &&
            (edit is null || target.Round == edit.RoundIndex)
            ? target
            : cell;
    }

    private static CellRef? Navigate(Game game, CellRef? current, RowEdit? edit, bool backwards)
    {
        if (edit is not null)
        {
            CellRef[] editingOrder = [.. Cells(edit.Draft, edit.RoundIndex, CellKind.Bid),
                .. Cells(edit.Draft, edit.RoundIndex, CellKind.Tricks)];
            var index = current is { } cell ? Array.IndexOf(editingOrder, cell) : -1;
            var next = backwards
                ? (index < 0 ? editingOrder.Length - 1 : index - 1)
                : index + 1;
            return next >= 0 && next < editingOrder.Length ? editingOrder[next] : null;
        }

        if (ActiveRound(game) is not { } roundIndex)
        {
            return null;
        }

        var round = game.Rounds[roundIndex];
        var kind = round.Entries.Any(entry => entry.Bid is null) ||
            round.Entries.Sum(entry => entry.Bid) == round.Cards
            ? CellKind.Bid
            : CellKind.Tricks;
        var order = Cells(round, roundIndex, kind).ToArray();
        if (backwards)
        {
            Array.Reverse(order);
        }

        var start = current is { } anchor ? Array.IndexOf(order, anchor) + 1 : 0;
        var candidates = order.Skip(start).Concat(order.Take(start));
        var dealerMustWait = kind == CellKind.Bid && round.Entries
            .Where((_, player) => player != round.DealerIndex)
            .Any(entry => entry.Bid is null);
        foreach (var candidate in candidates)
        {
            if (dealerMustWait && candidate.Player == round.DealerIndex)
            {
                continue;
            }

            var entry = round.Entries[candidate.Player];
            if ((kind == CellKind.Bid ? entry.Bid : entry.Tricks) is null)
            {
                return candidate;
            }
        }

        // Все ячейки заполнены. Фокус должен позволить исправить или подтвердить значение.
        return order[start % order.Length];
    }

    private static IEnumerable<CellRef> Cells(Round round, int roundIndex, CellKind kind)
    {
        var order = kind == CellKind.Bid ? BidRules.BidOrder(round) : BidRules.TrickOrder(round);
        return order.Select(player => new CellRef(roundIndex, player, kind));
    }

    private static int? ActiveRound(Game game)
    {
        if (GameCalculator.Status(game) == GameStatus.InProgress)
        {
            for (var index = 0; index < game.Rounds.Length; index++)
            {
                if (!game.Rounds[index].Closed)
                {
                    return index;
                }
            }
        }

        return null;
    }

    private static int? LastClosedRound(Game game)
    {
        for (var index = game.Rounds.Length - 1; index >= 0; index--)
        {
            if (game.Rounds[index].Closed)
            {
                return index;
            }
        }

        return null;
    }
}
