using System.Text.Json;
using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;

namespace ListPoker.Core.Storage;

internal static class GameFileValidation
{
    public static void Validate(Game game)
    {
        if (game.Id == Guid.Empty || game.Players.IsDefault ||
            game.Players.Length is < Game.MinPlayers or > Game.MaxPlayers ||
            game.FirstDealerIndex < 0 || game.FirstDealerIndex >= game.Players.Length ||
            game.Players.Any(player => player is null || string.IsNullOrWhiteSpace(player.Name) ||
                player.Name.Length > Player.MaxNameLength))
        {
            throw new JsonException("Некорректный идентификатор игры, состав игроков или первый раздающий.");
        }

        var plan = RoundPlanner.BuildRounds(game.Players.Length, game.FirstDealerIndex);
        if (game.Rounds.IsDefault || game.Rounds.Length != plan.Length)
        {
            throw new JsonException("Число раздач не соответствует плану игры.");
        }

        var foundOpenRound = false;
        for (var index = 0; index < plan.Length; index++)
        {
            var round = game.Rounds[index];
            var expected = plan[index];
            if (round is null || round.Number != expected.Number || round.Cards != expected.Cards ||
                round.Stage != expected.Stage || round.DealerIndex != expected.DealerIndex ||
                round.Entries.IsDefault || round.Entries.Length != expected.Entries.Length)
            {
                throw new JsonException($"Раздача {expected.Number} не соответствует плану игры.");
            }

            for (var player = 0; player < round.Entries.Length; player++)
            {
                var entry = round.Entries[player];
                if (entry is null || entry.Bid < 0 || entry.Bid > round.Cards ||
                    entry.Tricks < 0 || entry.Tricks > round.Cards ||
                    (round.Stage == RoundStage.FinalPlateau ? !entry.Dark : player == round.DealerIndex && entry.Dark))
                {
                    throw new JsonException($"Некорректные данные игрока {player + 1} в раздаче {round.Number}.");
                }
            }

            if (!round.Closed)
            {
                foundOpenRound = true;
                continue;
            }

            if (foundOpenRound || round.Entries.Any(entry => entry.Bid is null || entry.Tricks is null) ||
                !GameCalculator.RowErrors(index, round).IsEmpty)
            {
                throw new JsonException($"Некорректно закрыта раздача {round.Number}.");
            }
        }
    }
}
