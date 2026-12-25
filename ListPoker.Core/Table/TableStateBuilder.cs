using System.Collections.Immutable;
using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;
using ListPoker.Core.Session;

namespace ListPoker.Core.Table;

public static class TableStateBuilder
{
    /// <summary>Строит снимок для рендера. Для подсветки после правки передают сводку до её начала,
    /// для отмены или повтора — сводку до действия.</summary>
    public static TableState Build(GameSession session, CellRef? focus = null, int? entryBuffer = null,
        InputResult? inputResult = null, GameSummary? previousSummary = null) =>
        Build(session.Game, session.Summary, new(session.Edit, focus, entryBuffer, inputResult, previousSummary));

    /// <summary>Только подтверждённые данные игры, включая ввод в незакрытой раздаче.</summary>
    public static TableState ForExport(Game game, GameSummary summary) => Build(game, summary, null);

    private sealed record InputState(RowEdit? Edit, CellRef? Focus, int? Buffer, InputResult? Result, GameSummary? Previous);

    private static TableState Build(Game game, GameSummary summary, InputState? input)
    {
        int? dealer = input != null && summary.ActiveRoundIndex is { } active ? game.Rounds[active].DealerIndex : null;
        var headers = ImmutableArray.CreateBuilder<TableHeader>(game.Players.Length);
        var totals = ImmutableArray.CreateBuilder<TableTotal>(game.Players.Length);
        for (var player = 0; player < game.Players.Length; player++)
        {
            var place = summary.Places?[player];
            var score = summary.TotalScores[player];
            headers.Add(new(game.Players[player].Name, dealer == player, place == 1,
                place == 1 && summary.Status != GameStatus.InProgress));
            totals.Add(new(ScoreFormat.Number(score), Number(place), score < 0));
        }

        var rows = ImmutableArray.CreateBuilder<TableRow>(game.Rounds.Length);
        for (var index = 0; index < game.Rounds.Length; index++)
        {
            rows.Add(BuildRow(game, summary, index, input));
        }

        return new(headers.MoveToImmutable(), rows.MoveToImmutable(), totals.MoveToImmutable(),
            summary.Status == GameStatus.FinishedEarly ? summary.ClosedRoundCount : null) { Focus = input?.Focus };
    }

    private static TableRow BuildRow(Game game, GameSummary totals, int index, InputState? input)
    {
        var editing = input?.Edit?.RoundIndex == index;
        var round = editing ? input!.Edit!.Draft : game.Rounds[index];
        var summary = totals.Rounds[index];
        var previous = input?.Previous?.Rounds[index];
        var kind = editing ? TableRowKind.Editing : round.Closed ? TableRowKind.Closed
            : totals.ActiveRoundIndex != index ? TableRowKind.Future
            : input is null ? TableRowKind.Partial : TableRowKind.Active;
        var activeInput = kind == TableRowKind.Active && input?.Edit is null;
        var editable = activeInput || editing;
        var order = activeInput ? BidRules.BidOrder(round) : [];
        var forbidden = editable ? BidRules.ForbiddenDealerBid(round) : null;
        var suggestion = activeInput && InputRoute.CurrentPhase(round) == CellKind.Tricks
            ? InputRoute.SuggestedTricks(round) : null;

        var cells = ImmutableArray.CreateBuilder<PlayerCells>(game.Players.Length);
        for (var player = 0; player < game.Players.Length; player++)
        {
            var entry = round.Entries[player];
            var dealer = round.DealerIndex == player;
            var bid = InputCell(player, CellKind.Bid, entry.Bid);
            var emptyBid = bid.Text.Length == 0;
            bid = bid with
            {
                IsDark = kind != TableRowKind.Future && entry.Dark,
                CanToggleDark = editable && BidRules.CanToggleDark(round, player, editing).IsAllowed,
                ForbiddenBid = dealer && emptyBid ? forbidden : null,
                QueueNumber = activeInput && emptyBid ? order.IndexOf(player) + 1 : null,
            };
            var tricks = InputCell(player, CellKind.Tricks, entry.Tricks,
                suggestion is { } last && last.Player == player ? last.Value : null);
            var points = summary.Scores[player];
            var score = summary.Cumulative[player];
            var pointsCell = new TableCell(points is { } value ? ScoreFormat.Signed(value) : string.Empty, kind, dealer)
            {
                Outcome = points.HasValue ? Scoring.Outcome(entry.Bid!.Value, entry.Tricks!.Value) : null,
                Explanation = points.HasValue ? Scoring.Explain(entry.Bid!.Value, entry.Tricks!.Value, entry.Dark) : null,
            };
            var scoreCell = new TableCell(Number(score), kind, dealer)
            {
                IsNegative = score < 0,
                ScoreChanged = previous is not null && previous.Cumulative[player] != score,
            };
            cells.Add(new(bid, tricks, pointsCell, scoreCell));
        }

        return new(round.Number, round.Cards, game.Players[round.DealerIndex].Name, round.Stage,
            index > 0 && game.Rounds[index - 1].Stage != round.Stage, kind, cells.MoveToImmutable());

        TableCell InputCell(int player, CellKind column, int? value, int? suggested = null)
        {
            var cell = new CellRef(index, player, column);
            var focused = input?.Focus == cell;
            var buffer = focused && editable ? input?.Buffer : null;
            var text = kind == TableRowKind.Future ? string.Empty : Number(buffer ?? value ?? suggested);
            return new(text, kind, round.DealerIndex == player)
            {
                IsFocused = focused,
                EntryBuffer = buffer,
                SuggestedValue = buffer.HasValue ? null : suggested,
                HasError = input != null && kind != TableRowKind.Future && (summary.Errors.Any(error => error.Culprits.Contains(cell))
                    || input.Result?.Culprits.Contains(cell) == true),
            };
        }
    }

    private static string Number(int? value) => value.HasValue ? ScoreFormat.Number(value.Value) : string.Empty;
}
