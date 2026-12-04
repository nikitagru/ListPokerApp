using System.Globalization;
using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Session;
using ListPoker.Core.Tests.Calculation;
using Microsoft.Extensions.Time.Testing;

namespace ListPoker.Core.Tests.Session;

public class GameSessionTests
{
    [Fact]
    public void Full_three_player_game_matches_the_hand_calculated_totals()
    {
        var session = PlayThroughSession(GameScript.NewGame(), ThreePlayerGame.Rounds);

        session.Summary.ClosedRoundCount.Should().Be(28);
        session.Summary.TotalScores.Should().Equal(ThreePlayerGame.Totals);
        session.Summary.Places!.Value.Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Full_six_player_game_matches_the_calculator()
    {
        const int playerCount = 6;
        var game = GameScript.NewGame(players: playerCount, firstDealer: 4);
        var rounds = game.Rounds.Select(round =>
        {
            var cells = Enumerable.Repeat("0/0", playerCount).ToArray();
            var leftOfDealer = (round.DealerIndex + 1) % playerCount;
            cells[leftOfDealer] = string.Create(CultureInfo.InvariantCulture, $"0/{round.Cards}");
            return cells;
        }).ToArray();

        var session = PlayThroughSession(game, rounds);

        session.Summary.ClosedRoundCount.Should().Be(22);
    }

    [Theory]
    [InlineData(0, 1, "Нельзя заказать 1")]
    [InlineData(1, 0, "Пас запрещён")]
    public void Dealer_cannot_enter_the_forbidden_bid(int otherBid, int forbidden, string message)
    {
        var game = GameScript.NewGame().Enter(0, close: false, "/", $"{otherBid}/", "0/");
        var session = new GameSession(game, new FakeTimeProvider());

        var result = session.SetBid(0, 0, forbidden);

        result.IsAccepted.Should().BeFalse();
        result.Message.Should().Be(message);
        result.Culprits.Should().Equal(new CellRef(0, 0, CellKind.Bid));
        session.Game.Should().BeSameAs(game);
        session.CanUndo.Should().BeFalse();
    }

    [Fact]
    public void Non_dealers_can_bid_out_of_order_but_dealer_must_wait()
    {
        var session = new GameSession(GameScript.NewGame(), new FakeTimeProvider());

        session.SetBid(0, 2, 0).IsAccepted.Should().BeTrue();
        var result = session.SetBid(0, 0, 0);

        result.IsAccepted.Should().BeFalse();
        result.Culprits.Should().Equal(new CellRef(0, 1, CellKind.Bid));
        session.SetBid(0, 1, 0).IsAccepted.Should().BeTrue();
        session.SetBid(0, 0, 0).IsAccepted.Should().BeTrue();
    }

    [Fact]
    public void Dark_cannot_be_toggled_by_dealer_in_a_regular_round_or_once_tricks_are_entered()
    {
        var session = new GameSession(GameScript.NewGame(), new FakeTimeProvider());
        session.ToggleDark(0, 0).Message.Should().Be("Раздающему «в тёмную» недоступно");
        session.ToggleDark(0, 1).IsAccepted.Should().BeTrue();
        session.Game.Rounds[0].Entries[1].Dark.Should().BeTrue();
        session.ToggleDark(0, 1).IsAccepted.Should().BeTrue();
        session.Game.Rounds[0].Entries[1].Dark.Should().BeFalse();

        session.SetBid(0, 1, 0).IsAccepted.Should().BeTrue();
        session.SetBid(0, 2, 0).IsAccepted.Should().BeTrue();
        session.SetBid(0, 0, 0).IsAccepted.Should().BeTrue();
        session.SetTricks(0, 1, 0).IsAccepted.Should().BeTrue();

        var result = session.ToggleDark(0, 1);
        result.IsAccepted.Should().BeFalse();
        result.Message.Should().Be("Взятки уже вводятся: «в тёмную» больше не меняется");
        result.Culprits.Should().Equal(new CellRef(0, 1, CellKind.Bid));
    }

    [Fact]
    public void Dark_cannot_be_removed_in_final_plateau()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..25]);
        var session = new GameSession(game, new FakeTimeProvider());

        for (var player = 0; player < game.Players.Length; player++)
        {
            var result = session.ToggleDark(25, player);
            result.IsAccepted.Should().BeFalse();
            result.Message.Should().Be("В финальных раздачах все играют в тёмную");
        }

        session.Game.Should().BeSameAs(game);
        session.CanUndo.Should().BeFalse();
    }

    [Fact]
    public void Changing_or_clearing_a_bid_preserves_tricks_and_blocks_input_until_bids_are_valid()
    {
        var game = GameScript.NewGame().Enter(0, close: false, "0/", "0/1", "0/");
        var session = new GameSession(game, new FakeTimeProvider());

        session.SetBid(0, 1, 1).IsAccepted.Should().BeTrue();
        var error = session.Summary.Rounds[0].Errors.Should().ContainSingle().Which;
        error.Kind.Should().Be(RowErrorKind.BidSumEqualsCards);
        var blocked = session.SetTricks(0, 2, 0);
        blocked.IsAccepted.Should().BeFalse();
        blocked.Message.Should().Be(error.Message);
        blocked.Culprits.Should().Equal(error.Culprits);

        session.SetBid(0, 1, null).IsAccepted.Should().BeTrue();
        session.Game.Rounds[0].Entries[1].Bid.Should().BeNull();
        session.Summary.Rounds[0].Errors.Should().BeEmpty();
        session.SetTricks(0, 1, null).IsAccepted.Should().BeFalse();
        session.Game.Rounds[0].Entries[1].Tricks.Should().Be(1);

        session.SetBid(0, 1, 0).IsAccepted.Should().BeTrue();
        session.SetTricks(0, 1, null).IsAccepted.Should().BeTrue();
        session.Game.Rounds[0].Entries[1].Tricks.Should().BeNull();
    }

    [Fact]
    public void Tricks_require_all_bids_and_wrong_trick_sum_leaves_round_open()
    {
        var game = GameScript.NewGame().Enter(0, close: false, "/", "0/", "0/");
        var session = new GameSession(game, new FakeTimeProvider());

        var result = session.SetTricks(0, 1, 0);
        result.IsAccepted.Should().BeFalse();
        result.Culprits.Should().Equal(new CellRef(0, 0, CellKind.Bid));

        session.SetBid(0, 0, 0).IsAccepted.Should().BeTrue();
        for (var player = 0; player < 3; player++)
        {
            session.SetTricks(0, player, 0).IsAccepted.Should().BeTrue();
        }

        session.Game.Rounds[0].Closed.Should().BeFalse();
        session.Summary.ActiveRoundIndex.Should().Be(0);
        session.Summary.Rounds[0].Errors.Should().ContainSingle().Which.Message
            .Should().Be("Сумма взяток 0, должно быть 1");

        session.SetTricks(0, 1, 1).IsAccepted.Should().BeTrue();
        session.Game.Rounds[0].Closed.Should().BeTrue();
        session.Summary.ActiveRoundIndex.Should().Be(1);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void Bid_and_tricks_outside_the_range_are_rejected(int value)
    {
        var game = GameScript.NewGame().Enter(0, close: false, "0/", "0/", "0/");
        var session = new GameSession(game, new FakeTimeProvider());

        session.SetBid(0, 1, value).Culprits.Should().Equal(new CellRef(0, 1, CellKind.Bid));
        session.SetTricks(0, 1, value).Culprits.Should().Equal(new CellRef(0, 1, CellKind.Tricks));
        session.Game.Should().BeSameAs(game);
        session.CanUndo.Should().BeFalse();
    }

    [Fact]
    public void Undo_reopens_round_and_clears_the_last_trick_in_one_step()
    {
        var game = GameScript.NewGame().Enter(0, close: false, "0/0", "0/", "0/0");
        var session = new GameSession(game, new FakeTimeProvider());
        var initialSummary = session.Summary;
        var changes = new List<GameChangedEventArgs>();
        session.Changed += (_, change) => changes.Add(change);

        session.SetTricks(0, 1, 1).IsAccepted.Should().BeTrue();
        var closed = session.Game;
        closed.Rounds[0].Closed.Should().BeTrue();
        session.Summary.ActiveRoundIndex.Should().Be(1);
        session.SetBid(0, 1, 0).IsAccepted.Should().BeFalse();
        session.SetTricks(0, 1, 1).IsAccepted.Should().BeFalse();
        session.ToggleDark(0, 1).IsAccepted.Should().BeFalse();
        session.Undo();

        session.Game.Should().BeSameAs(game);
        session.Game.Rounds[0].Entries[1].Tricks.Should().BeNull();
        session.Summary.ActiveRoundIndex.Should().Be(0);
        changes.Should().HaveCount(2).And.OnlyContain(change => change.IsCommitted && !change.StatusChanged);
        changes[0].PreviousGame.Should().BeSameAs(game);
        changes[0].PreviousSummary.Should().BeSameAs(initialSummary);
        changes[0].NewGame.Should().BeSameAs(closed);
        changes[1].PreviousGame.Should().BeSameAs(closed);
        changes[1].PreviousSummary.Should().BeSameAs(changes[0].NewSummary);
        changes[1].NewSummary.Should().BeSameAs(session.Summary);
    }

    [Fact]
    public void Rejected_input_keeps_redo_and_an_accepted_action_clears_it()
    {
        var session = new GameSession(GameScript.NewGame(), new FakeTimeProvider());
        var changes = new List<GameChangedEventArgs>();
        session.Changed += (_, change) => changes.Add(change);
        session.Undo();
        session.Redo();
        changes.Should().BeEmpty();

        session.SetBid(0, 1, 0).IsAccepted.Should().BeTrue();
        var first = session.Game;
        session.ToggleDark(0, 1).IsAccepted.Should().BeTrue();
        var second = session.Game;
        session.Undo();
        session.Game.Should().BeSameAs(first);

        session.SetBid(1, 1, 0).IsAccepted.Should().BeFalse();
        session.SetBid(0, -1, 0).IsAccepted.Should().BeFalse();
        session.Game.Should().BeSameAs(first);
        session.CanRedo.Should().BeTrue();
        changes.Should().HaveCount(3);

        session.Redo();
        session.Game.Should().BeSameAs(second);
        session.Undo();
        session.SetBid(0, 2, 0).IsAccepted.Should().BeTrue();
        session.CanRedo.Should().BeFalse();
        session.Redo();
        session.Game.Rounds[0].Entries[1].Dark.Should().BeFalse();
        session.Game.Rounds[0].Entries[2].Bid.Should().Be(0);
    }

    [Fact]
    public void History_keeps_only_the_last_500_actions()
    {
        var session = new GameSession(GameScript.NewGame(), new FakeTimeProvider());
        session.ToggleDark(0, 1).IsAccepted.Should().BeTrue();
        var oldestRetained = session.Game;
        for (var step = 0; step < 500; step++)
        {
            session.ToggleDark(0, 1).IsAccepted.Should().BeTrue();
        }

        var latest = session.Game;
        for (var step = 0; step < 500; step++)
        {
            session.CanUndo.Should().BeTrue();
            session.Undo();
        }

        session.CanUndo.Should().BeFalse();
        session.Game.Should().BeSameAs(oldestRetained);
        for (var step = 0; step < 500; step++)
        {
            session.CanRedo.Should().BeTrue();
            session.Redo();
        }

        session.CanRedo.Should().BeFalse();
        session.Game.Should().BeSameAs(latest);
    }

    [Fact]
    public void Closing_final_round_sets_finish_time_and_undo_redo_restore_both_statuses()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..27])
            .Enter(27, close: false, "3*/3", "4*/4", "4*/");
        var time = new FakeTimeProvider(game.CreatedAt);
        var session = new GameSession(game, time);
        var changes = new List<GameChangedEventArgs>();
        session.Changed += (_, change) => changes.Add(change);

        time.Advance(TimeSpan.FromMinutes(10));
        var finishedAt = time.GetLocalNow();
        session.SetTricks(27, 2, 5).IsAccepted.Should().BeTrue();
        session.Game.FinishedAt.Should().Be(finishedAt);
        session.Summary.ActiveRoundIndex.Should().BeNull();
        session.Summary.Status.Should().Be(GameStatus.Finished);
        session.SetBid(27, 2, 4).IsAccepted.Should().BeFalse();

        session.Undo();
        session.Game.FinishedAt.Should().BeNull();
        session.Summary.ActiveRoundIndex.Should().Be(27);
        session.Summary.Status.Should().Be(GameStatus.InProgress);

        time.Advance(TimeSpan.FromMinutes(10));
        session.Redo();
        session.Game.FinishedAt.Should().Be(finishedAt);
        session.Summary.Status.Should().Be(GameStatus.Finished);
        changes.Should().HaveCount(3).And.OnlyContain(change => change.IsCommitted && change.StatusChanged);
    }

    private static GameSession PlayThroughSession(Game game, string[][] rounds)
    {
        var time = new FakeTimeProvider(game.CreatedAt);
        var expected = game.Play(rounds) with { FinishedAt = time.GetLocalNow() };
        var session = new GameSession(game, time);
        for (var index = 0; index < expected.Rounds.Length; index++)
        {
            var round = expected.Rounds[index];
            session.Summary.ActiveRoundIndex.Should().Be(index);
            for (var player = 0; player < game.Players.Length; player++)
            {
                var entry = round.Entries[player];
                if (entry.Dark != game.Rounds[index].Entries[player].Dark)
                {
                    session.ToggleDark(index, player).IsAccepted.Should().BeTrue();
                }

                if (player != round.DealerIndex)
                {
                    session.SetBid(index, player, entry.Bid).IsAccepted.Should().BeTrue();
                }
            }

            var dealer = round.DealerIndex;
            session.SetBid(index, dealer, round.Entries[dealer].Bid).IsAccepted.Should().BeTrue();
            for (var player = 0; player < game.Players.Length; player++)
            {
                session.SetTricks(index, player, round.Entries[player].Tricks).IsAccepted.Should().BeTrue();
            }
        }

        session.Game.Should().Be(expected);
        session.Summary.Should().BeEquivalentTo(GameCalculator.Calculate(expected), options => options.WithStrictOrdering());
        return session;
    }
}
