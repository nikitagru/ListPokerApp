using ListPoker.Core.Model;
using ListPoker.Core.Rules;
using ListPoker.Core.Session;
using ListPoker.Core.Table;
using ListPoker.Core.Tests.Calculation;

namespace ListPoker.Core.Tests.Table;

public class TableStateTests
{
    [Fact]
    public void Export_keeps_entered_values_without_suggested_tricks_or_input_markers()
    {
        var session = Session(NamedGame().Enter(0, false, "0/0", "0/0", "0/"));
        var state = TableStateBuilder.ForExport(session.Game, session.Summary);
        var row = state.Rows[0];

        state.Focus.Should().BeNull();
        state.Headers.Should().OnlyContain(h => !h.IsDealer);
        row.ShowActiveMarker.Should().BeFalse();
        row.Players.Select(p => p.Tricks.Text).Should().Equal("0", "0", "");
        row.Players.Should().OnlyContain(p => p.Tricks.SuggestedValue == null && !p.Tricks.HasError
            && !p.Bid.CanToggleDark && p.Bid.Text == "0" && p.Score.Text == "");
    }

    [Fact]
    public void Export_preserves_committed_scores_during_an_edit_and_omits_the_bid_queue()
    {
        var session = Session(NamedGame().Play(ThreePlayerGame.Rounds[..1]));
        var committed = session.Summary;
        var original = TableStateBuilder.Build(session);
        session.BeginEdit(0);
        session.SetTricks(0, 0, null);
        var state = TableStateBuilder.ForExport(session.Game, committed);

        state.Rows[0].ShowEditButtons.Should().BeFalse();
        state.Rows[0].Players.Should().Equal(original.Rows[0].Players);
        state.Totals.Should().Equal(original.Totals);
        state.Rows[1].Players.Should().OnlyContain(p => p.Bid.QueueNumber == null
            && p.Bid.ForbiddenBid == null && !p.Bid.CanToggleDark && !p.Bid.IsFocused);
        session.Edit.Should().NotBeNull();
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Opening_table_includes_the_plan_and_only_one_active_row(int players)
    {
        var game = GameScript.NewGame(players, firstDealer: players - 1);
        var state = TableStateBuilder.Build(Session(game), InputRoute.Initial(game));

        state.Headers.Select(header => header.Name).Should().Equal(game.Players.Select(player => player.Name));
        state.Headers.Where(header => header.IsDealer).Should().ContainSingle().Which.Name.Should().Be(game.Players[^1].Name);
        state.Headers.Should().OnlyContain(header => !header.IsLeader && !header.IsWinner);
        state.Totals.Should().OnlyContain(total => total.Score == "0" && total.Place == "" && !total.IsNegative);
        state.EarlyFinishAfterRound.Should().BeNull();
        state.Rows.Select(row => row.Cards).Should().Equal(game.Rounds.Select(round => round.Cards));
        state.Rows.Select(row => row.Number).Should().Equal(Enumerable.Range(1, game.Rounds.Length));
        state.Rows.Where(row => row.HasStageBoundary).Select(row => row.Stage)
            .Should().Equal(RoundStage.Plateau, RoundStage.Descent, RoundStage.FinalPlateau);
        state.Rows.Count(row => row.IsFinalPlateau).Should().Be(players);
        var active = state.Rows[0];
        active.ShowActiveMarker.Should().BeTrue();
        active.DealerName.Should().Be(game.Players[^1].Name);
        active.Players.Select(cell => cell.Bid.QueueNumber).Should().Equal(Enumerable.Range(1, players).Select(i => (int?)i));
        active.Players[0].Bid.IsFocused.Should().BeTrue();
        active.Players[^1].Bid.CanToggleDark.Should().BeFalse();
        active.Players[^1].Score.IsDealerBlock.Should().BeTrue();
        state.Rows.Skip(1).Should().OnlyContain(row => row.Kind == TableRowKind.Future && !row.ShowActiveMarker);
        state.Rows.Skip(1).SelectMany(row => row.Players).Should().OnlyContain(cells =>
            cells.Bid.Text == "" && !cells.Bid.IsDark && !cells.Bid.CanToggleDark && cells.Bid.QueueNumber == null
            && cells.Tricks.Text == "" && cells.Points.Text == "" && cells.Points.Explanation == null && cells.Score.Text == "");
    }

    [Fact]
    public void Dark_bids_change_the_queue_and_the_dealer_sees_only_a_possible_forbidden_bid()
    {
        var session = Session(NamedGame());
        session.ToggleDark(0, 1);
        var row = TableStateBuilder.Build(session).Rows[0];
        row.Players.Select(cell => cell.Bid.QueueNumber).Should().Equal(2, 1, 3);
        row.Players[1].Bid.IsDark.Should().BeTrue();
        HintBuilder.Build(session).Should().Be("Заказывает Боря (в тёмную)");

        session.SetBid(0, 1, 0);
        row = TableStateBuilder.Build(session).Rows[0];
        row.Players[1].Bid.Text.Should().Be("0");
        row.Players[1].Bid.QueueNumber.Should().BeNull();
        row.Players[2].Bid.ForbiddenBid.Should().BeNull();
        session.SetBid(0, 0, 0);
        TableStateBuilder.Build(session).Rows[0].Players[2].Bid.ForbiddenBid.Should().Be(1);
        HintBuilder.Build(session).Should().Be("Заказывает Вика (раздающий). Нельзя заказать 1.");
        session.SetBid(0, 0, 1);
        TableStateBuilder.Build(session).Rows[0].Players[2].Bid.ForbiddenBid.Should().Be(0);
        HintBuilder.Build(session).Should().Be("Заказывает Вика (раздающий). Пас запрещён.");
        session.SetBid(0, 1, 1);
        TableStateBuilder.Build(session).Rows[0].Players[2].Bid.ForbiddenBid.Should().BeNull();
        HintBuilder.Build(session).Should().Be("Заказывает Вика (раздающий)");
    }

    [Fact]
    public void Suggested_tricks_become_scores_and_places_only_after_confirmation()
    {
        var session = Session(NamedGame().Enter(0, false, "0/", "0/", "0/"));
        HintBuilder.Build(session).Should().Be("Осталось распределить взяток: 1");
        session.SetTricks(0, 0, 0);
        session.SetTricks(0, 1, 0);
        var focus = InputRoute.Initial(session.Game);
        var row = TableStateBuilder.Build(session, focus).Rows[0];
        var suggested = row.Players[2].Tricks;
        suggested.Text.Should().Be("1");
        suggested.SuggestedValue.Should().Be(1);
        suggested.IsFocused.Should().BeTrue();
        row.Players[2].Points.Text.Should().BeEmpty();
        row.Players.Should().OnlyContain(cells => !cells.Bid.CanToggleDark);
        session.Game.Rounds[0].Entries[2].Tricks.Should().BeNull();
        HintBuilder.Build(session, focus).Should().Be("Подтвердите взятки игрока «Вика»: 1 (Enter)");

        session.SetTricks(0, 2, 1);
        var state = TableStateBuilder.Build(session);
        state.Rows[0].Kind.Should().Be(TableRowKind.Closed);
        state.Rows[0].Players.Select(cells => cells.Points.Text).Should().Equal("+5", "+5", "+2");
        state.Rows[0].Players.Select(cells => cells.Points.Outcome).Should().Equal(BidOutcome.Exact, BidOutcome.Exact, BidOutcome.Over);
        state.Rows[0].Players[2].Tricks.SuggestedValue.Should().BeNull();
        state.Headers.Select(header => header.IsDealer).Should().Equal(true, false, false);
        state.Headers.Select(header => header.IsLeader).Should().Equal(true, true, false);
        state.Headers.Should().OnlyContain(header => !header.IsWinner);
        state.Totals.Select(total => total.Place).Should().Equal("1", "1", "3");
        state.Rows[1].ShowActiveMarker.Should().BeTrue();
        HintBuilder.TopBar(session).Should().Be("Раздача 2 из 28 · карт: 2 · сдаёт Аня · подъём");
    }

    [Fact]
    public void Rejection_highlights_culprits_and_has_priority_over_the_row_error()
    {
        var session = Session(NamedGame());
        HintBuilder.Build(session, new(0, 2, CellKind.Bid)).Should().Be("Раздающий заказывает после остальных игроков");
        var rejected = session.SetBid(0, 2, 1);
        var row = TableStateBuilder.Build(session, inputResult: rejected).Rows[0];
        row.Players.Select(cells => cells.Bid.HasError).Should().Equal(true, true, false);
        HintBuilder.Build(session, inputResult: rejected).Should().Be("Раздающий заказывает после остальных игроков");
        session.SetBid(0, 0, 0);
        session.SetBid(0, 1, 0);
        session.SetBid(0, 2, 0);
        session.SetTricks(0, 0, 1);
        session.SetTricks(0, 1, 1);
        session.SetTricks(0, 2, 0);
        HintBuilder.Build(session).Should().Be("Сумма взяток 2, должно быть 1");
        var outOfRange = session.SetBid(0, 0, 2);
        row = TableStateBuilder.Build(session, inputResult: outOfRange).Rows[0];
        row.Players.Should().OnlyContain(cells => cells.Tricks.HasError);
        row.Players.Select(cells => cells.Bid.HasError).Should().Equal(true, false, false);
        HintBuilder.Build(session, inputResult: outOfRange).Should().Be("Заказ должен быть от 0 до 1");
        TableStateBuilder.Build(session).Rows[0].Players[0].Bid.HasError.Should().BeFalse();
    }

    [Fact]
    public void Correcting_bids_can_suspend_and_restore_the_last_trick_suggestion()
    {
        var session = Session(NamedGame().Enter(0, false, "0/0", "0/0", "0/"));
        var last = new CellRef(0, 2, CellKind.Tricks);
        session.SetBid(0, 0, 1);
        TableStateBuilder.Build(session, last).Rows[0].Players[2].Tricks.SuggestedValue.Should().BeNull();
        HintBuilder.Build(session, last).Should().Be("Сумма заказов равна K (1)");
        session.SetBid(0, 0, null);
        HintBuilder.Build(session, last).Should().Be("Заказывает Аня");
        session.SetBid(0, 0, 0);
        TableStateBuilder.Build(session, last).Rows[0].Players[2].Tricks.SuggestedValue.Should().Be(1);
    }

    [Fact]
    public void Pending_digit_replaces_only_the_focused_value_including_a_suggestion()
    {
        var game = NamedGame().Play(ThreePlayerGame.Rounds[..9]).Enter(9, false, "0/0", "0/0", "0/");
        var session = Session(game);
        var focus = new CellRef(9, 2, CellKind.Tricks);
        var buffer = new NumberEntry();
        buffer.Digit(1, 10);
        var row = TableStateBuilder.Build(session, focus, buffer.PendingValue).Rows[9];
        row.Players[2].Tricks.Text.Should().Be("1");
        row.Players[2].Tricks.EntryBuffer.Should().Be(1);
        row.Players[2].Tricks.SuggestedValue.Should().BeNull();
        row.Players[0].Tricks.Text.Should().Be("0");
        row.Players[0].Tricks.EntryBuffer.Should().BeNull();
        HintBuilder.Build(session, focus, buffer.PendingValue).Should().Contain("подтвердите 1 (Enter)");
        buffer.Reset();
        TableStateBuilder.Build(session, focus, buffer.PendingValue).Rows[9].Players[2].Tricks.Text.Should().Be("10");
    }

    [Fact]
    public void Edit_uses_draft_input_and_preview_scores_but_keeps_the_active_dealer()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..2]);
        var session = Session(game);
        var original = session.Summary;
        var topBar = HintBuilder.TopBar(session);
        session.BeginEdit(0);
        session.SetBid(0, 0, 1);
        HintBuilder.Build(session).Should().Be("Сумма заказов равна K (1)");
        TableStateBuilder.Build(session).Rows[0].Players.Should().OnlyContain(cells => cells.Bid.HasError);
        session.SetBid(0, 2, 1);
        HintBuilder.Build(session).Should().Be("Правка раздачи 1: Enter — применить, Esc — отменить");

        var state = TableStateBuilder.Build(session, new(0, 0, CellKind.Bid));
        state.Rows[0].Kind.Should().Be(TableRowKind.Editing);
        state.Rows[0].ShowEditButtons.Should().BeTrue();
        state.Rows[0].ShowEditIcon.Should().BeTrue();
        state.Rows[0].Players[0].Bid.Text.Should().Be("1");
        state.Rows[0].Players[2].Bid.CanToggleDark.Should().BeTrue();
        state.Rows[0].Players[0].Points.Outcome.Should().Be(BidOutcome.Under);
        state.Rows[0].Players[0].Points.Text.Should().Be("−10");
        state.Rows[0].Players[0].Points.Explanation.Should().Be("заказ 1, взято 0, недобор 1: −10 × 1 = −10");
        state.Rows[0].Players[0].Score.IsNegative.Should().BeTrue();
        state.Rows[1].Players[2].Score.Text.Should().Be("−8");
        state.Totals[2].Should().Be(new TableTotal("−8", "3", true));
        state.Headers.Select(header => header.IsDealer).Should().Equal(false, false, true);
        state.Rows[2].Players.Should().OnlyContain(cells => !cells.Bid.CanToggleDark);
        HintBuilder.TopBar(session).Should().Be(topBar);
        session.Game.Should().BeSameAs(game);

        session.ApplyEdit().IsAccepted.Should().BeTrue();
        state = TableStateBuilder.Build(session, previousSummary: original);
        state.Rows[0].ShowEditButtons.Should().BeFalse();
        AssertChangedScores(state);
        var edited = session.Summary;
        session.Undo();
        AssertChangedScores(TableStateBuilder.Build(session, previousSummary: edited));
        var undone = session.Summary;
        session.Redo();
        AssertChangedScores(TableStateBuilder.Build(session, previousSummary: undone));
        TableStateBuilder.Build(session).Rows.SelectMany(row => row.Players).Should().OnlyContain(p => !p.Score.ScoreChanged);

        static void AssertChangedScores(TableState snapshot)
        {
            snapshot.Rows[0].Players.Select(p => p.Score.ScoreChanged).Should().Equal(true, false, true);
            snapshot.Rows[1].Players.Select(p => p.Score.ScoreChanged).Should().Equal(true, false, true);
            snapshot.Rows.Skip(2).SelectMany(row => row.Players).Should().OnlyContain(p => !p.Score.ScoreChanged);
        }
    }

    [Fact]
    public void Incomplete_edit_has_no_points_until_restored()
    {
        var session = Session(GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]));
        session.BeginEdit(0);
        session.SetTricks(0, 0, null);
        var state = TableStateBuilder.Build(session);
        state.Rows[0].Players.Should().OnlyContain(p => p.Points.Text == "" && p.Points.Outcome == null && p.Score.Text == "");
        state.Totals.Should().OnlyContain(t => t.Score == "0" && t.Place == "");
        var rejected = session.ApplyEdit();
        TableStateBuilder.Build(session, inputResult: rejected).Rows[0].Players[0].Tricks.HasError.Should().BeTrue();
        session.CancelEdit();
        TableStateBuilder.Build(session).Rows[0].Players[0].Points.Text.Should().Be("+5");
    }

    [Fact]
    public void Early_finish_hides_partial_input_and_resume_restores_it()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]).Enter(1, false, "0/", "/", "1*/");
        var session = Session(game);
        session.FinishEarly();
        var state = TableStateBuilder.Build(session);
        state.EarlyFinishAfterRound.Should().Be(1);
        state.IsFinishedEarly.Should().BeTrue();
        state.Headers.Should().OnlyContain(h => !h.IsDealer);
        state.Headers.Select(h => h.IsWinner).Should().Equal(true, false, true);
        state.Rows[1].Kind.Should().Be(TableRowKind.Future);
        state.Rows[1].Players.Should().OnlyContain(c => c.Bid.Text == "" && !c.Bid.IsDark && c.Bid.QueueNumber == null);
        HintBuilder.Build(session).Should().Be("Игра завершена досрочно");
        HintBuilder.TopBar(session).Should().Be("Игра завершена досрочно");
        session.Resume();
        state = TableStateBuilder.Build(session);
        state.EarlyFinishAfterRound.Should().BeNull();
        state.Rows[1].Players[2].Bid.Text.Should().Be("1");
        state.Rows[1].Players[2].Bid.IsDark.Should().BeTrue();
    }

    [Fact]
    public void Final_plateau_locks_dark_marks_and_finished_game_highlights_every_tied_winner()
    {
        var game = GameScript.NewGame();
        for (var index = 0; index < game.Rounds.Length; index++)
        {
            var cards = game.Rounds[index].Cards;
            var share = cards / 2;
            var rest = cards % 2;
            if (index == game.Rounds.Length - 1)
            {
                var active = Session(game);
                var row = TableStateBuilder.Build(active).Rows[index];
                row.IsFinalPlateau.Should().BeTrue();
                row.Players.Should().OnlyContain(cells => cells.Bid.IsDark && !cells.Bid.CanToggleDark);
                HintBuilder.TopBar(active).Should().EndWith("· финал");
            }

            game = game.Enter(index, true, $"{share}/{share}", $"{share}/{share}", $"{1 - rest}/{rest}");
        }

        var session = Session(game);
        var finished = TableStateBuilder.Build(session, InputRoute.Initial(game));
        finished.Headers.Select(h => h.IsWinner).Should().Equal(true, true, false);
        finished.Headers.Should().OnlyContain(h => !h.IsDealer);
        finished.Totals.Select(t => t.Place).Should().Equal("1", "1", "3");
        finished.Rows.Should().OnlyContain(row => row.Kind == TableRowKind.Closed && !row.ShowActiveMarker);
        finished.Rows[^1].Players[0].Bid.IsFocused.Should().BeTrue();
        finished.IsFinishedEarly.Should().BeFalse();
        HintBuilder.Build(session).Should().Be("Игра завершена");
        session.BeginEdit(0);
        HintBuilder.Build(session).Should().Contain("Правка раздачи 1");
        HintBuilder.TopBar(session).Should().Be("Игра завершена");
    }

    private static GameSession Session(Game game) => new(game, TimeProvider.System);

    private static Game NamedGame()
    {
        var game = GameScript.NewGame(firstDealer: 2);
        string[] names = ["Аня", "Боря", "Вика"];
        return game with { Players = [.. game.Players.Select((p, index) => p with { Name = names[index] })] };
    }
}
