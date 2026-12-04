using ListPoker.Core.Model;
using ListPoker.Core.Services;
using ListPoker.Core.Tests.Calculation;
using Microsoft.Extensions.Time.Testing;

namespace ListPoker.Core.Tests.Services;

public class GameLibraryTests
{
    [Fact]
    public async Task Loads_once_in_creation_order_and_selects_newest_unfinished()
    {
        var oldest = GameScript.NewGame();
        var unfinished = GameScript.NewGame() with { CreatedAt = oldest.CreatedAt.AddDays(1) };
        var finished = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1]) with
        {
            CreatedAt = oldest.CreatedAt.AddDays(2),
            FinishedEarly = true,
        };
        var store = new MemoryGameStore { UnreadableFiles = ["bad.json"] };
        store.Games[oldest.Id] = oldest;
        store.Games[unfinished.Id] = unfinished;
        store.Games[finished.Id] = finished;
        var library = new GameLibrary(store, new GameSaver(store), new FakeTimeProvider(oldest.CreatedAt));
        var events = 0;
        library.GamesChanged += (_, _) => events++;

        await Task.WhenAll(library.LoadAsync(), library.LoadAsync());

        store.LoadCalls.Should().Be(1);
        events.Should().Be(1);
        library.UnreadableCount.Should().Be(1);
        library.Games.Select(item => item.Game).Should().Equal(finished, unfinished, oldest);
        library.Games[0].Summary.Status.Should().Be(GameStatus.FinishedEarly);
        library.LastUnfinished.Should().BeSameAs(unfinished);
        library.Get(oldest.Id).Should().BeSameAs(oldest);
    }

    [Fact]
    public async Task Create_update_and_delete_publish_calculated_snapshots()
    {
        var older = GameScript.NewGame();
        var store = new MemoryGameStore();
        store.Games[older.Id] = older;
        var saver = new GameSaver(store);
        var time = new FakeTimeProvider(older.CreatedAt.AddDays(1));
        var library = new GameLibrary(store, saver, time);
        await library.LoadAsync();
        var events = 0;
        library.GamesChanged += (_, _) => events++;

        var created = library.Create(older.Players, firstDealer: 0);
        library.Games[0].Game.Should().BeSameAs(created);
        library.LastUnfinished.Should().BeSameAs(created);
        var updated = created.Enter(0, close: true, "0/0", "0/1", "0/0") with
        {
            FinishedEarly = true,
            FinishedAt = time.GetLocalNow(),
        };
        library.Update(updated);

        library.Games[0].Summary.TotalScores.Should().Equal(5, 2, 5);
        library.Games[0].Summary.Status.Should().Be(GameStatus.FinishedEarly);
        library.LastUnfinished.Should().BeSameAs(older);
        await saver.FlushAsync();
        store.Games[updated.Id].Should().BeSameAs(updated);
        (await library.Delete(created.Id)).Should().BeTrue();
        (await library.Delete(created.Id)).Should().BeFalse();
        library.Get(created.Id).Should().BeNull();
        store.Games.ContainsKey(created.Id).Should().BeFalse();
        events.Should().Be(3);
    }

    [Fact]
    public async Task Deleting_a_game_discards_queued_writes_after_the_in_flight_write()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new MemoryGameStore
        {
            BeforeSave = _ =>
            {
                entered.TrySetResult();
                return release.Task;
            },
        };
        var saver = new GameSaver(store);
        var library = new GameLibrary(store, saver, new FakeTimeProvider());
        var game = library.Create(GameScript.NewGame().Players, firstDealer: 0);
        Task<bool>? deletion = null;

        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            library.Update(game.Enter(0, close: false, "/", "0/", "/"));
            deletion = library.Delete(game.Id);
            deletion.IsCompleted.Should().BeFalse();
        }
        finally
        {
            release.TrySetResult();
            await saver.FlushAsync();
        }

        (await deletion!).Should().BeTrue();
        store.Saves.Should().Equal(game);
        store.Games.ContainsKey(game.Id).Should().BeFalse();
        library.Get(game.Id).Should().BeNull();
        FluentActions.Invoking(() => library.Update(game)).Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public async Task Failed_deletion_keeps_the_game_in_the_library()
    {
        var store = new MemoryGameStore { BeforeDelete = _ => Task.FromException(new IOException("in use")) };
        var saver = new GameSaver(store);
        var library = new GameLibrary(store, saver, new FakeTimeProvider());
        var game = library.Create(GameScript.NewGame().Players, firstDealer: 0);
        await saver.FlushAsync();

        await FluentActions.Awaiting(() => library.Delete(game.Id)).Should().ThrowAsync<IOException>();

        library.Get(game.Id).Should().BeSameAs(game);
        store.Games[game.Id].Should().BeSameAs(game);
        store.BeforeDelete = null;
        (await library.Delete(game.Id)).Should().BeTrue();
    }
}
