using ListPoker.Core.Model;
using ListPoker.Core.Session;
using ListPoker.Core.Tests.Calculation;
using Microsoft.Extensions.Time.Testing;

namespace ListPoker.Core.Tests.Session;

public class InputRouteTests
{
    [Theory]
    [InlineData(false, 1, 2)]
    [InlineData(true, 2, 1)]
    public void Bid_route_respects_dark_order_and_skips_filled_bids(bool dark, int first, int second)
    {
        var session = new GameSession(GameScript.NewGame(), new FakeTimeProvider());
        if (dark)
        {
            session.ToggleDark(0, 2).IsAccepted.Should().BeTrue();
        }

        var firstBid = new CellRef(0, first, CellKind.Bid);
        var secondBid = new CellRef(0, second, CellKind.Bid);
        var dealerBid = new CellRef(0, 0, CellKind.Bid);
        InputRoute.Initial(session.Game).Should().Be(firstBid);
        InputRoute.Next(session.Game, firstBid).Should().Be(secondBid);
        InputRoute.Previous(session.Game, secondBid).Should().Be(firstBid);

        session.SetBid(0, second, 0).IsAccepted.Should().BeTrue();
        InputRoute.Next(session.Game, secondBid).Should().Be(firstBid);
        session.SetBid(0, first, 0).IsAccepted.Should().BeTrue();
        InputRoute.Next(session.Game, firstBid).Should().Be(dealerBid);
        session.SetBid(0, 0, 0).IsAccepted.Should().BeTrue();
        InputRoute.Next(session.Game, dealerBid).Should().Be(new CellRef(0, 1, CellKind.Tricks));
    }

    [Fact]
    public void Queue_numbers_follow_dark_toggle()
    {
        var session = new GameSession(GameScript.NewGame(), new FakeTimeProvider());
        InputRoute.QueueNumber(session.Game.Rounds[0], 2).Should().Be(2);
        session.ToggleDark(0, 2).IsAccepted.Should().BeTrue();
        InputRoute.QueueNumber(session.Game.Rounds[0], 2).Should().Be(1);
        InputRoute.QueueNumber(session.Game.Rounds[0], 1).Should().Be(2);
        InputRoute.QueueNumber(session.Game.Rounds[0], 0).Should().Be(3);
        session.ToggleDark(0, 2).IsAccepted.Should().BeTrue();
        InputRoute.QueueNumber(session.Game.Rounds[0], 2).Should().Be(2);
    }

    [Fact]
    public void Tricks_route_uses_seating_order_and_moves_to_next_round_on_closure()
    {
        var game = GameScript.NewGame().Enter(0, close: false, "0/", "0/", "0*/");
        var session = new GameSession(game, new FakeTimeProvider());
        var first = new CellRef(0, 1, CellKind.Tricks);
        var second = new CellRef(0, 2, CellKind.Tricks);
        var last = new CellRef(0, 0, CellKind.Tricks);

        InputRoute.Initial(game).Should().Be(first);
        InputRoute.Next(game, first).Should().Be(second);
        InputRoute.Previous(game, first).Should().Be(last);
        session.SetTricks(0, 1, 1).IsAccepted.Should().BeTrue();
        session.SetTricks(0, 2, 0).IsAccepted.Should().BeTrue();
        InputRoute.Initial(session.Game).Should().Be(last);

        session.SetTricks(0, 0, 0).IsAccepted.Should().BeTrue();
        InputRoute.Next(session.Game, last).Should().Be(new CellRef(1, 2, CellKind.Bid));
    }

    [Fact]
    public void Route_stays_in_bids_when_bids_need_correction()
    {
        var game = GameScript.NewGame().Enter(0, close: false, "0/", "1/1", "0/");
        var bid = new CellRef(0, 1, CellKind.Bid);
        var trick = new CellRef(0, 1, CellKind.Tricks);

        InputRoute.Initial(game).Should().Be(bid);
        InputRoute.Next(game, trick).Should().Be(bid);
        InputRoute.Next(game, bid).Should().Be(new CellRef(0, 2, CellKind.Bid));
    }

    [Fact]
    public void Route_can_correct_a_filled_trick_when_the_sum_is_wrong()
    {
        var game = GameScript.NewGame().Enter(0, close: false, "0/0", "0/0", "0/0");
        var first = new CellRef(0, 1, CellKind.Tricks);
        var last = new CellRef(0, 0, CellKind.Tricks);

        InputRoute.Initial(game).Should().Be(first);
        InputRoute.Next(game, last).Should().Be(first);
        InputRoute.Previous(game, first).Should().Be(last);
    }

    [Theory]
    [InlineData("0/2", "0/", "0/0", 1, 1)]
    [InlineData("0/2", "0/1", "0/", 2, 0)]
    [InlineData("0/2", "0/2", "0/", null, null)]
    [InlineData("0/", "0/1", "0/", null, null)]
    [InlineData("0/2", "0/1", "0/0", null, null)]
    public void Suggested_tricks_requires_one_empty_cell_and_a_valid_remainder(
        string first, string second, string third, int? player, int? value)
    {
        var round = GameScript.NewGame().Enter(2, close: false, first, second, third).Rounds[2];
        var suggestion = InputRoute.SuggestedTricks(round);

        if (player is { } index)
        {
            suggestion.Should().Be((index, value!.Value));
            round.Entries[index].Tricks.Should().BeNull();
        }
        else
        {
            suggestion.Should().BeNull();
        }
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 27)]
    public void Finished_game_initial_focus_is_in_last_closed_round(bool finishedEarly, int last)
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..(last + 1)]) with { FinishedEarly = finishedEarly };
        var cell = new CellRef(last, 0, CellKind.Bid);

        InputRoute.Initial(game).Should().Be(cell);
        InputRoute.Next(game, cell).Should().BeNull();
        InputRoute.Previous(game, cell).Should().BeNull();
    }

    [Fact]
    public void Arrows_follow_physical_cells_including_closed_rows()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]);
        var bid = new CellRef(1, 0, CellKind.Bid);
        var trick = new CellRef(1, 0, CellKind.Tricks);
        var nextBid = new CellRef(1, 1, CellKind.Bid);
        var closedBid = new CellRef(0, 0, CellKind.Bid);

        InputRoute.Move(game, bid, InputKey.Right).Should().Be(trick);
        InputRoute.Move(game, trick, InputKey.Right).Should().Be(nextBid);
        InputRoute.Move(game, nextBid, InputKey.Left).Should().Be(trick);
        InputRoute.Move(game, trick, InputKey.Left).Should().Be(bid);
        InputRoute.Move(game, bid, InputKey.Up).Should().Be(closedBid);
        InputRoute.Move(game, closedBid, InputKey.Down).Should().Be(bid);
        InputRoute.Move(game, closedBid, InputKey.Up).Should().Be(closedBid);
        InputRoute.Move(game, closedBid, InputKey.Left).Should().Be(closedBid);
        InputRoute.Move(game, bid, InputKey.Enter).Should().Be(bid);
    }

    [Fact]
    public void Draft_route_uses_all_draft_cells_and_ends_on_last_trick()
    {
        var session = new GameSession(GameScript.NewGame().Play(ThreePlayerGame.Rounds[..2]), new FakeTimeProvider());
        session.BeginEdit(1).IsAccepted.Should().BeTrue();
        session.ToggleDark(1, 0).IsAccepted.Should().BeTrue();
        var game = session.Game;
        var edit = session.Edit;
        var first = new CellRef(1, 0, CellKind.Bid);
        var second = new CellRef(1, 2, CellKind.Bid);
        var dealerBid = new CellRef(1, 1, CellKind.Bid);
        var firstTrick = new CellRef(1, 2, CellKind.Tricks);
        var last = new CellRef(1, 1, CellKind.Tricks);

        InputRoute.Initial(game, edit).Should().Be(first);
        InputRoute.Next(game, first, edit).Should().Be(second);
        InputRoute.Next(game, dealerBid, edit).Should().Be(firstTrick);
        InputRoute.Previous(game, firstTrick, edit).Should().Be(dealerBid);
        InputRoute.Previous(game, first, edit).Should().BeNull();
        InputRoute.Next(game, last, edit).Should().BeNull();
        InputRoute.Move(game, first, InputKey.Up, edit).Should().Be(first);
        InputRoute.Move(game, first, InputKey.Down, edit).Should().Be(first);
        InputRoute.Move(game, first, InputKey.Right, edit).Should().Be(new CellRef(1, 0, CellKind.Tricks));
    }
}
