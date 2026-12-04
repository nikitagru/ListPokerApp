using System.Collections.Concurrent;
using System.Collections.Immutable;
using ListPoker.Core.Model;
using ListPoker.Core.Storage;

namespace ListPoker.Core.Tests.Services;

internal sealed class MemoryGameStore : IGameStore
{
    private int loadCalls;

    public ConcurrentDictionary<Guid, Game> Games { get; } = new();
    public ConcurrentQueue<Game> Saves { get; } = new();
    public ImmutableArray<string> UnreadableFiles { get; init; } = [];
    public Func<Game, Task>? BeforeSave { get; set; }
    public Func<Guid, Task>? BeforeDelete { get; set; }
    public int LoadCalls => loadCalls;

    public Task<GameLoadResult> LoadAllAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Interlocked.Increment(ref loadCalls);
        return Task.FromResult(new GameLoadResult([.. Games.Values], UnreadableFiles));
    }

    public async Task SaveAsync(Game game, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        Saves.Enqueue(game);
        if (BeforeSave is { } before)
        {
            await before(game);
        }

        Games[game.Id] = game;
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (BeforeDelete is { } before)
        {
            await before(id);
        }

        Games.TryRemove(id, out _);
    }
}
