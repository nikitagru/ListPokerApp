using ListPoker.Core.Services;
using ListPoker.Core.Tests.Calculation;

namespace ListPoker.Core.Tests.Services;

public class GameSaverTests
{
    [Fact]
    public async Task Writes_one_snapshot_at_a_time_and_coalesces_pending_updates_by_game()
    {
        var first = GameScript.NewGame();
        var second = GameScript.NewGame();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new MemoryGameStore
        {
            BeforeSave = game =>
            {
                if (!ReferenceEquals(game, first))
                {
                    return Task.CompletedTask;
                }

                entered.SetResult();
                return release.Task;
            },
        };
        var saver = new GameSaver(store);
        var latestFirst = first.Enter(0, close: false, "0/", "0/", "0/");
        var latestSecond = second.Enter(0, close: false, "/", "0/", "1/");

        saver.Enqueue(first);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            saver.Enqueue(first.Enter(0, close: false, "/", "0/", "/"));
            saver.Enqueue(second);
            saver.Enqueue(latestFirst);
            saver.Enqueue(latestSecond);
            saver.FlushAsync().IsCompleted.Should().BeFalse();
            store.Saves.Should().Equal(first);
        }
        finally
        {
            release.TrySetResult();
            await saver.FlushAsync();
        }

        store.Saves.Should().Equal(first, latestFirst, latestSecond);
        store.Games[first.Id].Should().BeSameAs(latestFirst);
        store.Games[second.Id].Should().BeSameAs(latestSecond);
    }

    [Fact]
    public async Task Failure_is_reported_without_spinning_and_next_update_saves_the_latest_snapshot()
    {
        var game = GameScript.NewGame();
        var failure = new IOException("disk full");
        var store = new MemoryGameStore { BeforeSave = _ => Task.FromException(failure) };
        var saver = new GameSaver(store);
        var notifications = new List<Exception?>();
        saver.LastErrorChanged += (_, _) => notifications.Add(saver.LastError);

        saver.Enqueue(game);
        await saver.FlushAsync();

        saver.LastError.Should().BeSameAs(failure);
        notifications.Should().Equal(failure);
        store.Saves.Should().Equal(game);

        store.BeforeSave = null;
        var latest = game.Enter(0, close: false, "/", "0/", "/");
        saver.Enqueue(latest);
        await saver.FlushAsync();

        saver.LastError.Should().BeNull();
        notifications.Should().Equal(failure, null);
        store.Saves.Should().Equal(game, latest);
        store.Games[game.Id].Should().BeSameAs(latest);
    }

    [Fact]
    public async Task Enqueue_for_another_game_retries_unsaved_snapshot()
    {
        var first = GameScript.NewGame();
        var second = GameScript.NewGame();
        var store = new MemoryGameStore { BeforeSave = _ => Task.FromException(new IOException("disk full")) };
        var saver = new GameSaver(store);
        saver.Enqueue(first);
        await saver.FlushAsync();
        store.BeforeSave = null;

        saver.Enqueue(second);
        await saver.FlushAsync();

        store.Saves.Should().Equal(first, first, second);
        store.Games.Values.Should().BeEquivalentTo([first, second]);
        saver.LastError.Should().BeNull();
    }
}
