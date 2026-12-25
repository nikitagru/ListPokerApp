using System.Collections.Immutable;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;
using ListPoker.Core.Services;

namespace ListPoker.Core.Statistics;

/// <summary>Пересчёт по текущему снимку библиотеки игр и справочника игроков.</summary>
public static class StatisticsCalculator
{
    public static ImmutableArray<PlayerStats> Calculate(IEnumerable<GameLibraryEntry> games,
        IEnumerable<Player> players, int? playerCount = null)
    {
        var totals = players.ToDictionary(player => player.Id, player => new Totals(player));
        foreach (var (game, summary) in FinishedGames(games, playerCount))
        {
            for (var seat = 0; seat < game.Players.Length; seat++)
            {
                if (totals.TryGetValue(game.Players[seat].PlayerId, out var player))
                {
                    player.Add(game, seat, summary.Places!.Value[seat], summary.TotalScores[seat]);
                }
            }
        }

        return [.. totals.Values.Select(player => player.Build(playerCount.HasValue))];
    }

    public static ImmutableArray<int> AvailablePlayerCounts(IEnumerable<GameLibraryEntry> games) =>
        [.. FinishedGames(games, null).Select(entry => entry.Game.Players.Length).Distinct().Order()];

    public static ImmutableArray<PlayerGame> PlayerGames(IEnumerable<GameLibraryEntry> games,
        Guid playerId, int? playerCount = null)
    {
        var history = new List<PlayerGame>();
        foreach (var (game, summary) in FinishedGames(games, playerCount))
        {
            for (var seat = 0; seat < game.Players.Length; seat++)
            {
                if (game.Players[seat].PlayerId != playerId) continue;

                history.Add(new PlayerGame(game.Id, game.CreatedAt,
                    [.. game.Players.Where(p => p.PlayerId != playerId).Select(p => p.Name)],
                    summary.Places!.Value[seat], summary.TotalScores[seat]));
                break;
            }
        }

        return [.. history.OrderByDescending(row => row.CreatedAt).ThenBy(row => row.GameId)];
    }

    private static IEnumerable<GameLibraryEntry> FinishedGames(IEnumerable<GameLibraryEntry> games, int? playerCount) =>
        games.Where(entry => entry.Summary.Status != GameStatus.InProgress &&
            (playerCount is null || entry.Game.Players.Length == playerCount));

    private sealed class Totals(Player player)
    {
        private int games;
        private int wins;
        private int rounds;
        private int exact;
        private int dark;
        private long places;
        private long scores;
        private int best = int.MinValue;
        private int worst = int.MaxValue;

        public void Add(Game game, int seat, int place, int score)
        {
            games++;
            if (place == 1) wins++;
            places += place;
            scores += score;
            best = Math.Max(best, score);
            worst = Math.Min(worst, score);

            foreach (var round in game.Rounds)
            {
                if (!round.Closed) continue;
                rounds++;
                var entry = round.Entries[seat];
                if (Scoring.Outcome(entry.Bid!.Value, entry.Tricks!.Value) == BidOutcome.Exact) exact++;
                if (entry.Dark && round.Stage != RoundStage.FinalPlateau) dark++;
            }
        }

        public PlayerStats Build(bool singleSize)
        {
            var comparable = singleSize && games > 0;
            return new PlayerStats(player, games, wins,
                games > 0 ? (double)wins / games : null,
                rounds > 0 ? (double)exact / rounds : null,
                dark,
                comparable ? (double)places / games : null,
                comparable ? (double)scores / games : null,
                comparable ? best : null,
                comparable ? worst : null);
        }
    }
}
