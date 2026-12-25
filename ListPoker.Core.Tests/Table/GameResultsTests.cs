using ListPoker.Core.Model;
using ListPoker.Core.Session;
using ListPoker.Core.Table;
using ListPoker.Core.Tests.Calculation;

namespace ListPoker.Core.Tests.Table;

public class GameResultsTests
{
    [Fact]
    public void Early_finish_lists_tied_winners_first_and_ignores_partial_round()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]).Enter(1, false, "0/", "/", "1*/");
        var session = new GameSession(game, TimeProvider.System);
        session.FinishEarly();
        var results = GameResults.Build(session.Game, session.Summary);

        results.Progress.Should().Be($"Сыграна 1 раздача из {game.Rounds.Length}");
        results.Winners.Should().Be("Победители — А, В");
        results.Players.Should().Equal(new PlayerResult(1, "А", "5"), new PlayerResult(1, "В", "5"),
            new PlayerResult(3, "Б", "2"));
        session.Resume();
        session.Game.Rounds[1].Should().Be(game.Rounds[1]);
    }

    [Fact]
    public void Full_game_shows_winner_and_final_scores_without_progress()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds) with { FinishedAt = DateTimeOffset.UnixEpoch };
        var session = new GameSession(game, TimeProvider.System);
        var results = GameResults.Build(game, session.Summary);

        results.Progress.Should().BeNull();
        results.Winners.Should().Be("Победитель — А");
        results.Players.Select(p => p.Score).Should().Equal("507", "500", "376");
    }

    [Theory]
    [InlineData(1, "раздачи", "Сыграна 1 раздача")]
    [InlineData(2, "раздач", "Сыграно 2 раздачи")]
    [InlineData(11, "раздач", "Сыграно 11 раздач")]
    [InlineData(12, "раздач", "Сыграно 12 раздач")]
    [InlineData(21, "раздачи", "Сыграна 21 раздача")]
    [InlineData(24, "раздач", "Сыграно 24 раздачи")]
    public void Round_count_agrees_with_the_sentence(int count, string word, string progress)
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..count]);
        var session = new GameSession(game, TimeProvider.System);
        session.FinishEarly();
        GameResults.Confirmation(count, 28).Should().Be(
            $"Завершить игру после {count} {word} из 28? Места будут определены по текущему счёту");
        GameResults.Build(session.Game, session.Summary).Progress.Should().Be($"{progress} из 28");
    }

    [Fact]
    public void Finished_game_edit_rejects_bad_sum_then_applies_correction_as_one_action()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]);
        var session = new GameSession(game, TimeProvider.System);
        session.FinishEarly();
        var input = new TableInput(session);
        input.Handle(new(InputKey.F2));
        input.Handle(new(InputKey.Digit1));
        input.Handle(new(InputKey.Enter));
        input.Result!.IsAccepted.Should().BeFalse();
        var state = TableStateBuilder.Build(session, input.Focus, inputResult: input.Result);
        state.Rows[0].Players[0].Bid.HasError.Should().BeTrue();
        session.CanResume.Should().BeFalse();
        input.Select(new(0, 1, CellKind.Bid));
        input.Handle(new(InputKey.Digit1));
        input.ApplyEdit();
        session.Edit.Should().BeNull();
        session.CanResume.Should().BeTrue();
        GameResults.Build(session.Game, session.Summary).Winners.Should().Be("Победитель — Б");
        input.Handle(new(InputKey.Z, KeyModifiers.Ctrl));
        session.Game.Rounds[0].Should().Be(game.Rounds[0]);
    }
}
