using System.Globalization;
using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;

namespace ListPoker.Core.Services;

/// <summary>Строка списка игр с данными на момент последнего обновления библиотеки.</summary>
public sealed record GameListItem(Guid Id, string Date, string Players, string Status, string Result)
{
    public static GameListItem Build(Game game, GameSummary summary)
    {
        var status = summary.Status switch
        {
            GameStatus.InProgress => $"Раздача {summary.ActiveRoundIndex + 1} из {game.Rounds.Length}",
            GameStatus.Finished => "Завершена",
            GameStatus.FinishedEarly => $"Завершена досрочно ({summary.ClosedRoundCount} из {game.Rounds.Length})",
            _ => throw new ArgumentOutOfRangeException(nameof(summary)),
        };

        var result = summary.Status == GameStatus.InProgress
            ? string.Empty
            : string.Join(", ", summary.Winners.Select(player =>
                $"{game.Players[player].Name} — {ScoreFormat.Number(summary.TotalScores[player])}"));

        return new GameListItem(
            game.Id,
            game.CreatedAt.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture),
            string.Join(", ", game.Players.Select(player => player.Name)),
            status,
            result);
    }
}
