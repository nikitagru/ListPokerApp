using System.Collections.Immutable;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;
using ListPoker.Core.Table;

namespace ListPokerApp.Prototype;

/// <summary>Заполненный образец на 28 строк для проверки прокрутки, масштаба и снимка таблицы.</summary>
internal static class PrototypeTable
{
    private static readonly string[] Names = ["Аня", "Боря", "Вика", "Гоша", "Даша", "Константин Длинный"];

    public static TableState Create(int playerCount, int activeRow, int seed = 42)
    {
        var random = new Random(seed);
        var scores = new int[playerCount];
        var rows = ImmutableArray.CreateBuilder<TableRow>(28);
        foreach (var (cards, stage) in Plan())
        {
            var index = rows.Count;
            var dealer = index % playerCount;
            var kind = index == activeRow ? TableRowKind.Active : TableRowKind.Closed;
            var players = ImmutableArray.CreateBuilder<PlayerCells>(playerCount);
            var otherBids = 0;
            for (var player = 0; player < playerCount; player++)
            {
                var bid = random.Next(0, Math.Min(cards, 4) + 1);
                var tricks = random.NextDouble() < 0.55 ? bid : random.Next(0, Math.Min(cards, 5) + 1);
                var dark = stage == RoundStage.FinalPlateau || (player != dealer && random.NextDouble() < 0.12);
                var points = Scoring.Score(bid, tricks, dark);
                scores[player] += points;
                if (player != dealer) otherBids += bid;

                var cell = new TableCell(ScoreFormat.Number(bid), kind, player == dealer);
                players.Add(new(
                    cell with { IsDark = dark, CanToggleDark = kind == TableRowKind.Active && player != dealer && stage != RoundStage.FinalPlateau },
                    cell with { Text = ScoreFormat.Number(tricks) },
                    cell with { Text = ScoreFormat.Signed(points), Outcome = Scoring.Outcome(bid, tricks) },
                    cell with { Text = ScoreFormat.Number(scores[player]), IsNegative = scores[player] < 0 }));
            }

            if (kind == TableRowKind.Active && cards >= otherBids)
            {
                var cells = players[dealer];
                players[dealer] = cells with { Bid = cells.Bid with { Text = "", ForbiddenBid = cards - otherBids } };
            }
            rows.Add(new(index + 1, cards, Names[dealer], stage, index > 0 && rows[index - 1].Stage != stage,
                kind, players.MoveToImmutable()));
        }

        var totals = scores.Select(score => new TableTotal(ScoreFormat.Number(score),
            ScoreFormat.Number(1 + scores.Count(other => other > score)), score < 0)).ToImmutableArray();
        var headers = Names.Take(playerCount).Select((name, player) =>
            new TableHeader(name, player == activeRow % playerCount, totals[player].Place == "1", false)).ToImmutableArray();
        return new(headers, rows.MoveToImmutable(), totals, null);
    }

    private static IEnumerable<(int Cards, RoundStage Stage)> Plan()
    {
        const int maxCards = 12;
        const int plateau = 3;
        for (var cards = 1; cards < maxCards; cards++)
        {
            yield return (cards, RoundStage.Ascent);
        }

        for (var i = 0; i < plateau; i++)
        {
            yield return (maxCards, RoundStage.Plateau);
        }

        for (var cards = maxCards - 1; cards >= 1; cards--)
        {
            yield return (cards, RoundStage.Descent);
        }

        for (var i = 0; i < plateau; i++)
        {
            yield return (maxCards, RoundStage.FinalPlateau);
        }
    }
}
