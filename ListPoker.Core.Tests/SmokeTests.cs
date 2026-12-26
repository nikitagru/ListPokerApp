using ListPoker.Core.Session;
using ListPoker.Core.Table;
using ListPoker.Core.Tests.Calculation;

namespace ListPoker.Core.Tests;

public class SmokeTests
{
    [Fact]
    public void Reopening_an_early_finish_preserves_partial_input_but_starts_a_new_history()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]);
        var session = new GameSession(game, TimeProvider.System);
        session.SetBid(1, 0, 1).IsAccepted.Should().BeTrue();
        session.FinishEarly().IsAccepted.Should().BeTrue();

        var reopened = new GameSession(session.Game, TimeProvider.System);
        reopened.CanUndo.Should().BeFalse();
        reopened.CanResume.Should().BeTrue();
        reopened.Resume().IsAccepted.Should().BeTrue();

        var table = TableStateBuilder.Build(reopened);
        table.Rows[1].Kind.Should().Be(TableRowKind.Active);
        table.Rows[1].Players[0].Bid.Text.Should().Be("1");
        table.Totals.Select(t => t.Score).Should().Equal("5", "2", "5");
        reopened.Undo();
        reopened.CanResume.Should().BeTrue();
        reopened.CanUndo.Should().BeFalse();
    }
}
