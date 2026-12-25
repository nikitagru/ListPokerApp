using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Services;
using ListPoker.Core.Statistics;
using ListPoker.Core.Tests.Calculation;

namespace ListPoker.Core.Tests.Statistics;

public class StatisticsCalculatorTests
{
    [Fact]
    public void Early_finish_counts_each_tied_winner_and_ignores_the_open_round()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1])
            .Enter(1, false, "1*/1", "0/", "0/") with { FinishedEarly = true };
        var players = game.Players.Select(p => new Player(p.PlayerId, p.Name)).ToArray();

        var stats = StatisticsCalculator.Calculate([Entry(game)], players, 3);

        stats.Should().BeEquivalentTo(new[]
        {
            new PlayerStats(players[0], 1, 1, 1, 1, 0, 1, 5, 5, 5),
            new PlayerStats(players[1], 1, 0, 0, 0, 0, 3, 2, 2, 2),
            new PlayerStats(players[2], 1, 1, 1, 1, 0, 1, 5, 5, 5),
        });
    }

    [Fact]
    public void Full_game_includes_exact_passes_and_final_rounds_but_excludes_compulsory_dark_bids()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds);
        var player = FirstPlayer(game);

        var stats = StatisticsCalculator.Calculate([Entry(game)], [player], 3);

        stats.Should().ContainSingle().Which.Should().Be(
            new PlayerStats(player, 1, 1, 1, 21d / 28, 2, 1, 507, 507, 507));
    }

    [Fact]
    public void Accuracy_weights_rounds_while_wins_places_and_scores_weight_games()
    {
        var game = GameScript.NewGame();
        var first = game.Play(ThreePlayerGame.Rounds[..2]) with { FinishedEarly = true };
        var second = game.Enter(0, true, "1/0", "1/1", "0/0") with { Id = Guid.NewGuid(), FinishedEarly = true };
        var player = FirstPlayer(first);
        GameLibraryEntry[] games = [Entry(first), Entry(second)];

        StatisticsCalculator.Calculate(games, [player], 3).Single().Should().Be(
            new PlayerStats(player, 2, 1, 0.5, 2d / 3, 0, 2, 2.5, 15, -10));
        StatisticsCalculator.Calculate(games, [player]).Single().Should().Be(
            new PlayerStats(player, 2, 1, 0.5, 2d / 3, 0, null, null, null, null));
    }

    [Fact]
    public void Directory_controls_membership_and_names_even_after_deletion_and_name_reuse()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]) with { FinishedEarly = true };
        var renamed = FirstPlayer(game) with { Name = "Анна" };
        var replacement = new Player(Guid.NewGuid(), game.Players[2].Name);

        var stats = StatisticsCalculator.Calculate([Entry(game)], [renamed, replacement], 3);

        stats.Should().HaveCount(2);
        stats.Single(s => s.Player == renamed).Wins.Should().Be(1);
        stats.Single(s => s.Player == replacement).Should().Be(
            new PlayerStats(replacement, 0, 0, null, null, 0, null, null, null, null));
        StatisticsCalculator.PlayerGames([Entry(game)], replacement.Id).Should().BeEmpty();
    }

    [Fact]
    public void Size_filter_matches_seats_by_id_and_excludes_games_in_progress()
    {
        var three = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]) with { FinishedEarly = true };
        var four = WithSecondSeat(4, three.Players[0]).Enter(0, true, "0/0", "0*/1", "0/0", "0/0")
            with { FinishedEarly = true };
        var five = WithSecondSeat(5, three.Players[0]).Enter(0, true, "0/0", "0*/1", "0/0", "0/0", "0/0");
        var player = FirstPlayer(three);
        GameLibraryEntry[] games = [Entry(five), Entry(four), Entry(three)];

        StatisticsCalculator.AvailablePlayerCounts(games).Should().Equal(3, 4);
        StatisticsCalculator.Calculate(games, [player]).Single().Should().Be(
            new PlayerStats(player, 2, 1, 0.5, 0.5, 1, null, null, null, null));
        StatisticsCalculator.Calculate(games, [player], 4).Single().Should().Be(
            new PlayerStats(player, 1, 0, 0, 0, 1, 4, 4, 4, 4));
        StatisticsCalculator.Calculate(games, [player], 5).Single().Games.Should().Be(0);
        StatisticsCalculator.PlayerGames(games, player.Id, 5).Should().BeEmpty();
    }

    [Fact]
    public void Available_sizes_are_unique_and_independent_of_directory_membership()
    {
        var six = GameScript.NewGame(6).Enter(0, true, "0/1", "0/0", "0/0", "0/0", "0/0", "0/0")
            with { FinishedEarly = true };
        var five = GameScript.NewGame(5).Enter(0, true, "0/1", "0/0", "0/0", "0/0", "0/0")
            with { FinishedEarly = true };
        GameLibraryEntry[] games = [Entry(six), Entry(five), Entry(six with { Id = Guid.NewGuid() })];

        StatisticsCalculator.Calculate(games, []).Should().BeEmpty();
        StatisticsCalculator.AvailablePlayerCounts(games).Should().Equal(5, 6);
    }

    [Fact]
    public void History_uses_creation_dates_and_saved_opponents_in_seat_order()
    {
        var older = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]) with { FinishedEarly = true };
        var newer = WithSecondSeat(4, older.Players[0]).Enter(0, true, "0/0", "0/1", "0/0", "0/0")
            with { FinishedEarly = true, CreatedAt = older.CreatedAt.AddDays(1) };
        var unrelated = GameScript.NewGame().Play(ThreePlayerGame.Rounds);
        GameLibraryEntry[] games = [Entry(older), Entry(unrelated), Entry(newer)];
        var id = older.Players[0].PlayerId;

        var history = StatisticsCalculator.PlayerGames(games, id);

        history.Select(row => row.GameId).Should().Equal(newer.Id, older.Id);
        history[0].CreatedAt.Should().Be(newer.CreatedAt);
        history[0].Opponents.Should().Equal("Гость", "В", "Г");
        history[0].Place.Should().Be(4);
        history[0].Score.Should().Be(2);
        history[1].Opponents.Should().Equal("Б", "В");
        StatisticsCalculator.PlayerGames(games, id, 3).Should().ContainSingle().Which.Should().BeEquivalentTo(history[1]);
    }

    [Fact]
    public void Recalculation_uses_only_the_current_library_snapshot()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]) with { FinishedEarly = true };
        var player = FirstPlayer(game);
        var games = new List<GameLibraryEntry> { Entry(game) };
        StatisticsCalculator.Calculate(games, [player]).Single().Wins.Should().Be(1);

        games[0] = Entry(game.Enter(0, true, "0/1", "0/0", "0/0"));
        StatisticsCalculator.Calculate(games, [player]).Single().Wins.Should().Be(0);
        StatisticsCalculator.PlayerGames(games, player.Id).Single().Score.Should().Be(2);

        games[0] = Entry(game with { FinishedEarly = false });
        StatisticsCalculator.AvailablePlayerCounts(games).Should().BeEmpty();
        StatisticsCalculator.PlayerGames(games, player.Id).Should().BeEmpty();
        games.Clear();
        StatisticsCalculator.Calculate(games, [player]).Single().Games.Should().Be(0);
    }

    private static Game WithSecondSeat(int count, GamePlayer player)
    {
        var game = GameScript.NewGame(count);
        return game with
        {
            Players = game.Players.SetItem(0, new GamePlayer("Гость", Guid.NewGuid())).SetItem(1, player),
        };
    }

    private static GameLibraryEntry Entry(Game game) => new(game, GameCalculator.Calculate(game));

    private static Player FirstPlayer(Game game) => new(game.Players[0].PlayerId, game.Players[0].Name);
}
