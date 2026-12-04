using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Session;
using ListPoker.Core.Tests.Calculation;
using Microsoft.Extensions.Time.Testing;

namespace ListPoker.Core.Tests.Session;

public class GameSessionEditTests
{
    [Fact]
    public void Applied_edit_updates_later_scores_and_is_one_undoable_action()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..5]);
        var session = new GameSession(game, new FakeTimeProvider());
        var changes = new List<GameChangedEventArgs>();
        session.Changed += (_, change) => changes.Add(change);

        session.BeginEdit(1).IsAccepted.Should().BeTrue();
        session.SetTricks(1, 0, 0).IsAccepted.Should().BeTrue();
        session.SetTricks(1, 1, 1).IsAccepted.Should().BeTrue();

        session.Game.Should().BeSameAs(game);
        session.Edit!.Draft.Entries[1].Tricks.Should().Be(1);
        session.Summary.ActiveRoundIndex.Should().Be(5);
        session.Summary.Rounds[1].Cumulative.Should().Equal(-5, 4, 7);
        session.Summary.TotalScores.Should().Equal(15, 50, 42);
        changes.Should().HaveCount(3).And.OnlyContain(change => !change.IsCommitted && !change.StatusChanged);
        changes.Should().OnlyContain(change => change.PreviousGame == game && change.NewGame == game);

        session.ApplyEdit().IsAccepted.Should().BeTrue();

        session.Edit.Should().BeNull();
        session.Game.Rounds[1].Entries[0].Tricks.Should().Be(0);
        session.Game.Rounds[1].Entries[1].Tricks.Should().Be(1);
        session.Summary.TotalScores.Should().Equal(15, 50, 42);
        changes.Should().HaveCount(4);
        changes[^1].IsCommitted.Should().BeTrue();
        changes[^1].NewGame.Should().BeSameAs(session.Game);
        changes[^1].PreviousSummary.Should().BeSameAs(changes[^2].NewSummary);

        session.Undo();
        session.Game.Should().BeSameAs(game);
        session.Summary.TotalScores.Should().Equal(35, 53, 42);
        session.CanUndo.Should().BeFalse();
        session.Redo();
        session.Summary.TotalScores.Should().Equal(15, 50, 42);
        session.Edit.Should().BeNull();
    }

    [Fact]
    public void Cancelling_discards_preview_and_preserves_redo()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..2]);
        var session = new GameSession(game, new FakeTimeProvider());
        session.SetBid(2, 0, 1).IsAccepted.Should().BeTrue();
        var next = session.Game;
        session.Undo();
        var changes = new List<GameChangedEventArgs>();
        session.Changed += (_, change) => changes.Add(change);

        session.BeginEdit(0).IsAccepted.Should().BeTrue();
        session.ToggleDark(0, 1).IsAccepted.Should().BeTrue();
        session.Edit!.Draft.Entries[1].Dark.Should().BeTrue();
        session.Summary.TotalScores.Should().Equal(15, 9, 7);
        session.CancelEdit();
        session.CancelEdit();

        session.Edit.Should().BeNull();
        session.Game.Should().BeSameAs(game);
        session.Summary.TotalScores.Should().Equal(15, 7, 7);
        session.CanUndo.Should().BeFalse();
        session.CanRedo.Should().BeTrue();
        changes.Should().HaveCount(3).And.OnlyContain(change => !change.IsCommitted);
        session.Redo();
        session.Game.Should().BeSameAs(next);
    }

    [Fact]
    public void Incomplete_edit_is_previewed_and_rejected_with_missing_cells()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..2]);
        var session = new GameSession(game, new FakeTimeProvider());
        session.BeginEdit(0).IsAccepted.Should().BeTrue();
        session.SetBid(0, 2, null).IsAccepted.Should().BeTrue();
        session.SetTricks(0, 1, null).IsAccepted.Should().BeTrue();
        session.SetBid(0, 0, 0).IsAccepted.Should().BeTrue();
        session.Summary.ClosedRoundCount.Should().Be(2);
        session.Summary.ActiveRoundIndex.Should().Be(2);
        session.Summary.Rounds[0].Scores.Should().AllSatisfy(score => score.Should().BeNull());
        session.Summary.TotalScores.Should().Equal(10, 5, 2);

        var draft = session.Edit;
        var summary = session.Summary;
        var result = session.ApplyEdit();

        result.IsAccepted.Should().BeFalse();
        result.Culprits.Should().Equal(new CellRef(0, 2, CellKind.Bid), new CellRef(0, 1, CellKind.Tricks));
        session.Game.Should().BeSameAs(game);
        session.Edit.Should().BeSameAs(draft);
        session.Summary.Should().BeSameAs(summary);
    }

    [Fact]
    public void Draft_can_show_both_sum_errors_but_cannot_be_applied_until_fixed()
    {
        var session = new GameSession(GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]), new FakeTimeProvider());
        session.BeginEdit(0).IsAccepted.Should().BeTrue();
        session.SetBid(0, 0, 1).IsAccepted.Should().BeTrue();
        session.SetTricks(0, 2, 1).IsAccepted.Should().BeTrue();
        var errors = session.Summary.Rounds[0].Errors;
        errors.Select(error => error.Kind).Should().Equal(RowErrorKind.BidSumEqualsCards, RowErrorKind.TrickSumMismatch);

        var result = session.ApplyEdit();

        result.IsAccepted.Should().BeFalse();
        result.Culprits.Should().Equal(errors.SelectMany(error => error.Culprits));
        session.Edit.Should().NotBeNull();
        session.SetBid(0, 1, 1).IsAccepted.Should().BeTrue();
        session.SetTricks(0, 1, 0).IsAccepted.Should().BeTrue();
        session.ApplyEdit().IsAccepted.Should().BeTrue();
        session.Edit.Should().BeNull();
    }

    [Fact]
    public void Draft_validates_range_and_dark_rules()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds);
        var session = new GameSession(game, new FakeTimeProvider());
        session.BeginEdit(0).IsAccepted.Should().BeTrue();
        var draft = session.Edit;
        session.SetBid(0, 1, 2).Culprits.Should().Equal(new CellRef(0, 1, CellKind.Bid));
        session.SetTricks(0, 1, -1).Culprits.Should().Equal(new CellRef(0, 1, CellKind.Tricks));
        session.ToggleDark(0, 0).Message.Should().Be("Раздающему «в тёмную» недоступно");
        session.Edit.Should().BeSameAs(draft);
        session.CancelEdit();

        session.BeginEdit(25).IsAccepted.Should().BeTrue();
        session.ToggleDark(25, 0).Message.Should().Be("В финальных раздачах все играют в тёмную");
    }

    [Fact]
    public void Editing_a_finished_game_can_change_the_winner()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds);
        var session = new GameSession(game, new FakeTimeProvider());
        session.Summary.Winners.Should().Equal(0);
        session.CanBeginEdit(1).Should().BeTrue();

        session.BeginEdit(1).IsAccepted.Should().BeTrue();
        session.SetTricks(1, 0, 0).IsAccepted.Should().BeTrue();
        session.SetTricks(1, 1, 1).IsAccepted.Should().BeTrue();
        session.ApplyEdit().IsAccepted.Should().BeTrue();

        session.Summary.Winners.Should().Equal(1);
        session.Summary.Status.Should().Be(GameStatus.Finished);
        session.Game.FinishedAt.Should().Be(game.FinishedAt);
        session.FinishEarly().IsAccepted.Should().BeFalse();
        session.Resume().IsAccepted.Should().BeFalse();
    }

    [Fact]
    public void Editing_requires_a_closed_round_and_blocks_other_actions()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..2]);
        var session = new GameSession(game, new FakeTimeProvider());
        session.CanBeginEdit(-1).Should().BeFalse();
        session.BeginEdit(2).IsAccepted.Should().BeFalse();
        session.BeginEdit(game.Rounds.Length).IsAccepted.Should().BeFalse();
        session.ApplyEdit().IsAccepted.Should().BeFalse();
        session.SetBid(2, 0, 1).IsAccepted.Should().BeTrue();
        session.SetBid(2, 1, 1).IsAccepted.Should().BeTrue();
        session.Undo();
        var current = session.Game;
        session.CanFinishEarly.Should().BeTrue();
        session.BeginEdit(0).IsAccepted.Should().BeTrue();
        var changes = new List<GameChangedEventArgs>();
        session.Changed += (_, change) => changes.Add(change);

        session.CanBeginEdit(1).Should().BeFalse();
        session.BeginEdit(1).IsAccepted.Should().BeFalse();
        session.SetBid(2, 0, 1).IsAccepted.Should().BeFalse();
        session.SetTricks(2, 0, 1).IsAccepted.Should().BeFalse();
        session.ToggleDark(2, 0).IsAccepted.Should().BeFalse();
        session.CanUndo.Should().BeFalse();
        session.CanRedo.Should().BeFalse();
        session.Undo();
        session.Redo();
        session.CanFinishEarly.Should().BeFalse();
        session.FinishEarly().IsAccepted.Should().BeFalse();
        session.Game.Should().BeSameAs(current);
        changes.Should().BeEmpty();

        session.CancelEdit();
        session.CanUndo.Should().BeTrue();
        session.CanRedo.Should().BeTrue();
        session.CanFinishEarly.Should().BeTrue();
    }

    [Fact]
    public void Cannot_finish_without_a_closed_round_or_resume_an_in_progress_game()
    {
        var game = GameScript.NewGame().Enter(0, close: false, "0/0", "0/", "0/0");
        var session = new GameSession(game, new FakeTimeProvider());
        var changes = new List<GameChangedEventArgs>();
        session.Changed += (_, change) => changes.Add(change);

        session.CanFinishEarly.Should().BeFalse();
        session.FinishEarly().IsAccepted.Should().BeFalse();
        session.CanResume.Should().BeFalse();
        session.Resume().IsAccepted.Should().BeFalse();
        session.Game.Should().BeSameAs(game);
        session.CanUndo.Should().BeFalse();
        changes.Should().BeEmpty();
    }

    [Fact]
    public void Finishing_early_and_resuming_keep_open_round_and_support_undo_redo()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1])
            .Enter(1, close: false, "1/1", "0/", "0/");
        var time = new FakeTimeProvider(game.CreatedAt);
        var session = new GameSession(game, time);
        var changes = new List<GameChangedEventArgs>();
        session.Changed += (_, change) => changes.Add(change);
        time.Advance(TimeSpan.FromMinutes(10));

        session.FinishEarly().IsAccepted.Should().BeTrue();
        var finished = session.Game;
        finished.FinishedEarly.Should().BeTrue();
        finished.FinishedAt.Should().Be(time.GetLocalNow());
        finished.Rounds[1].Should().BeSameAs(game.Rounds[1]);
        session.Summary.Status.Should().Be(GameStatus.FinishedEarly);
        session.Summary.ActiveRoundIndex.Should().BeNull();
        session.Summary.TotalScores.Should().Equal(5, 2, 5);
        session.CanFinishEarly.Should().BeFalse();
        session.CanResume.Should().BeTrue();
        session.SetTricks(1, 1, 0).IsAccepted.Should().BeFalse();

        session.Undo();
        session.Game.Should().BeSameAs(game);
        session.Summary.Status.Should().Be(GameStatus.InProgress);
        time.Advance(TimeSpan.FromMinutes(10));
        session.Redo();
        session.Game.Should().BeSameAs(finished);
        session.Summary.Status.Should().Be(GameStatus.FinishedEarly);

        session.Resume().IsAccepted.Should().BeTrue();
        var resumed = session.Game;
        resumed.Should().Be(game);
        session.Summary.ActiveRoundIndex.Should().Be(1);
        session.Summary.Status.Should().Be(GameStatus.InProgress);
        session.CanResume.Should().BeFalse();
        session.CanFinishEarly.Should().BeTrue();

        session.Undo();
        session.Game.Should().BeSameAs(finished);
        session.Summary.ActiveRoundIndex.Should().BeNull();
        session.Redo();
        session.Game.Should().BeSameAs(resumed);
        session.Summary.ActiveRoundIndex.Should().Be(1);
        changes.Should().HaveCount(6).And.OnlyContain(change => change.IsCommitted && change.StatusChanged);
    }

    [Fact]
    public void Early_finished_game_can_be_edited_and_resume_waits_for_the_edit()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]) with { FinishedEarly = true };
        var session = new GameSession(game, new FakeTimeProvider());
        session.CanBeginEdit(0).Should().BeTrue();
        session.BeginEdit(0).IsAccepted.Should().BeTrue();
        session.CanResume.Should().BeFalse();
        session.Resume().IsAccepted.Should().BeFalse();
        session.Summary.ActiveRoundIndex.Should().BeNull();
        session.CancelEdit();
        session.CanResume.Should().BeTrue();
    }
}
