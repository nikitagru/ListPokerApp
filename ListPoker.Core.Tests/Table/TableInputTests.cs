using ListPoker.Core.Model;
using ListPoker.Core.Session;
using ListPoker.Core.Table;
using ListPoker.Core.Tests.Calculation;

namespace ListPoker.Core.Tests.Table;

public class TableInputTests
{
    [Theory]
    [InlineData(3)]
    [InlineData(6)]
    public void Complete_game_with_zero_bids_and_confirmed_remainder(int players)
    {
        var session = new GameSession(GameScript.NewGame(players), TimeProvider.System);
        var input = new TableInput(session);
        foreach (var round in session.Game.Rounds)
        {
            for (var i = 0; i < players * 2 - 1; i++)
                input.Handle(new(InputKey.Digit0));

            input.Focus.Should().Be(new CellRef(round.Number - 1, round.DealerIndex, CellKind.Tricks));
            input.Handle(new(round.Number % 2 == 0 ? InputKey.Tab : InputKey.Enter));
            var closed = session.Game.Rounds[round.Number - 1];
            closed.Closed.Should().BeTrue();
            closed.Entries[round.DealerIndex].Tricks.Should().Be(round.Cards);
        }
        session.Game.FinishedAt.Should().NotBeNull();
        input.Handle(new(InputKey.Z, KeyModifiers.Ctrl));
        input.Focus.Should().Be(InputRoute.Initial(session.Game));
        session.Game.Rounds[^1].Closed.Should().BeFalse();
        input.Handle(new(InputKey.Y, KeyModifiers.Ctrl));
        session.Game.Rounds[^1].Closed.Should().BeTrue();
    }

    [Fact]
    public void Three_players_can_enter_ten_eleven_and_twelve_for_both_bids_and_tricks()
    {
        var session = new GameSession(GameScript.NewGame(), TimeProvider.System);
        var input = new TableInput(session);
        foreach (var round in session.Game.Rounds)
        {
            var first = input.Focus!.Value.Player;
            if (round.Cards >= 10)
            {
                EnterTwoDigits(round.Cards);
                input.Handle(new(InputKey.Digit1));
                input.Handle(new(InputKey.Enter));
                input.Handle(new(InputKey.Digit0));
                EnterTwoDigits(round.Cards);
                input.Handle(new(InputKey.Digit0));
            }
            else
            {
                for (var i = 0; i < 5; i++) input.Handle(new(InputKey.Digit0));
            }
            input.Handle(new(InputKey.Enter));
            var closed = session.Game.Rounds[round.Number - 1];
            closed.Closed.Should().BeTrue();
            if (round.Cards >= 10)
            {
                closed.Entries[first].Bid.Should().Be(round.Cards);
                closed.Entries[first].Tricks.Should().Be(round.Cards);
            }
        }
        session.Game.FinishedAt.Should().NotBeNull();

        void EnterTwoDigits(int number)
        {
            var cell = input.Focus;
            input.Handle(new(InputKey.Digit1));
            input.Focus.Should().Be(cell);
            input.NumberEntry.PendingValue.Should().Be(1);
            input.Handle(new(InputKey.Digit0 + (number - 10)));
            input.NumberEntry.PendingValue.Should().BeNull();
        }
    }

    [Fact]
    public void Rejected_bid_keeps_focus_and_can_be_replaced()
    {
        var session = new GameSession(GameScript.NewGame(), TimeProvider.System);
        var input = new TableInput(session);
        input.Handle(new(InputKey.Digit0));
        input.Handle(new(InputKey.Digit0));
        var dealer = input.Focus!.Value;
        input.Handle(new(InputKey.Digit1));
        input.Result!.Message.Should().Be("Нельзя заказать 1");
        input.Focus.Should().Be(dealer);
        input.Handle(new(InputKey.Digit0));
        input.Focus.Should().Be(new CellRef(0, 1, CellKind.Tricks));
        input.Select(dealer);
        input.Handle(new(InputKey.Delete));
        session.Game.Rounds[0].Entries[0].Bid.Should().BeNull();
        input.Focus.Should().Be(dealer);
    }

    [Fact]
    public void Pointer_keyboard_and_navigation_share_the_same_focus()
    {
        var session = new GameSession(GameScript.NewGame(), TimeProvider.System);
        var input = new TableInput(session);
        var cell = new CellRef(0, 2, CellKind.Bid);
        input.Select(cell);
        input.Handle(new(InputKey.Space));
        session.Game.Rounds[0].Entries[2].Dark.Should().BeTrue();
        input.Handle(new(InputKey.Tab));
        input.Focus.Should().Be(new CellRef(0, 1, CellKind.Bid));
        input.Handle(new(InputKey.Tab, KeyModifiers.Shift));
        input.Focus.Should().Be(cell);
        input.Handle(new(InputKey.Down));
        input.Handle(new(InputKey.Digit0));
        input.Focus.Should().Be(cell with { Round = 1 });
        session.Game.Rounds[1].Entries[2].Bid.Should().BeNull();
        input.Handle(new(InputKey.Up));
        input.Handle(new(InputKey.Right));
        input.Focus.Should().Be(cell with { Kind = CellKind.Tricks });
    }

    [Fact]
    public void Single_click_on_closed_row_does_not_move_focus_or_interrupt_input()
    {
        var game = GameScript.NewGame().Enter(0, true, "0/1", "0/0", "0/0");
        var session = new GameSession(game, TimeProvider.System);
        var input = new TableInput(session);
        input.Select(new CellRef(0, 0, CellKind.Bid)).Should().BeFalse();
        input.Focus.Should().Be(InputRoute.Initial(game));
        input.Handle(new(InputKey.Up));
        input.Handle(new(InputKey.F2));
        session.Edit!.RoundIndex.Should().Be(0);
        input.Handle(new(InputKey.Digit1));
        input.Handle(new(InputKey.Escape));
        session.Game.Should().BeSameAs(game);
        input.Focus.Should().Be(InputRoute.Initial(game));
    }

    [Fact]
    public void Two_digit_entry_can_be_cancelled_rejected_or_confirmed()
    {
        var game = GameScript.NewGame();
        for (var i = 0; i < 9; i++) game = game.Enter(i, true, $"0/{i + 1}", "0/0", "0/0");
        var session = new GameSession(game, TimeProvider.System);
        var input = new TableInput(session);
        var first = input.Focus!.Value;
        foreach (var key in new[] { InputKey.Escape, InputKey.Backspace, InputKey.Delete })
        {
            input.Handle(new(InputKey.Digit1));
            input.NumberEntry.PendingValue.Should().Be(1);
            input.Handle(new(key));
            input.NumberEntry.PendingValue.Should().BeNull();
            session.CanUndo.Should().BeFalse();
        }
        input.Handle(new(InputKey.Digit1));
        input.Handle(new(InputKey.Digit2));
        input.Result!.IsAccepted.Should().BeFalse();
        input.Focus.Should().Be(first);
        input.Handle(new(InputKey.Digit1));
        input.Handle(new(InputKey.Digit0));
        session.Game.Rounds[9].Entries[first.Player].Bid.Should().Be(10);
        var second = input.Focus!.Value;
        input.Handle(new(InputKey.Digit1));
        input.Handle(new(InputKey.Tab));
        session.Game.Rounds[9].Entries[second.Player].Bid.Should().Be(1);
    }
}
