using ListPoker.Core.Calculation;
using ListPoker.Core.Services;
using ListPoker.Core.Tests.Calculation;

namespace ListPoker.Core.Tests.Services;

public class GameListItemTests
{
    [Theory]
    [InlineData(0, "Раздача 1 из 28")]
    [InlineData(6, "Раздача 7 из 28")]
    public void In_progress_shows_the_active_round_without_a_result(int closedRounds, string status)
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..closedRounds]);
        game = game with
        {
            Players =
            [
                game.Players[0] with { Name = "Аня" },
                game.Players[1] with { Name = "Боря" },
                game.Players[2] with { Name = "Вика" },
            ],
        };

        var item = GameListItem.Build(game, GameCalculator.Calculate(game));

        item.Should().Be(new GameListItem(game.Id, "12.10.2026 19:40", "Аня, Боря, Вика", status, ""));
    }

    [Fact]
    public void Finished_game_shows_the_winner_and_total()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds);

        var item = GameListItem.Build(game, GameCalculator.Calculate(game));

        item.Status.Should().Be("Завершена");
        item.Result.Should().Be("А — 507");
    }

    [Fact]
    public void Early_finish_lists_all_tied_winners_and_counts_only_closed_rounds()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]);
        game = game.Enter(1, close: false, ThreePlayerGame.Rounds[1]) with { FinishedEarly = true };

        var item = GameListItem.Build(game, GameCalculator.Calculate(game));

        item.Status.Should().Be("Завершена досрочно (1 из 28)");
        item.Result.Should().Be("А — 5, В — 5");
    }
}
