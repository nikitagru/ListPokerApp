using System.Collections.Immutable;
using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;

namespace ListPoker.Core.Table;

public sealed record PlayerResult(int Place, string Name, string Score);

public sealed record GameResults(string Winners, string? Progress, ImmutableArray<PlayerResult> Players)
{
    public static GameResults Build(Game game, GameSummary summary)
    {
        if (summary.Status == GameStatus.InProgress || summary.Places is not { } places)
            throw new InvalidOperationException("Игра ещё не завершена");

        var players = game.Players.Select((player, index) =>
            new PlayerResult(places[index], player.Name, ScoreFormat.Number(summary.TotalScores[index])))
            .OrderBy(player => player.Place).ToImmutableArray();
        var winners = players.Where(player => player.Place == 1).Select(player => player.Name).ToArray();
        var title = winners.Length == 1 ? "Победитель" : "Победители";
        var count = summary.ClosedRoundCount;
        var progress = summary.Status == GameStatus.FinishedEarly
            ? $"{(Singular(count) ? "Сыграна" : "Сыграно")} {count} {RoundWord(count)} из {game.Rounds.Length}"
            : null;
        return new($"{title} — {string.Join(", ", winners)}", progress, players);
    }

    public static string Confirmation(int count, int total) =>
        $"Завершить игру после {count} {(Singular(count) ? "раздачи" : "раздач")} из {total}? " +
        "Места будут определены по текущему счёту";

    private static bool Singular(int count) => count % 10 == 1 && count % 100 != 11;

    private static string RoundWord(int count) => count % 100 is >= 11 and <= 14 ? "раздач" :
        (count % 10) switch { 1 => "раздача", 2 or 3 or 4 => "раздачи", _ => "раздач" };
}
