using System.Collections.Immutable;
using ListPoker.Core.Calculation;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;
using ListPoker.Core.Storage;

namespace ListPoker.Core.Services;

public sealed record GameLibraryEntry(Game Game, GameSummary Summary);

/// <summary>Библиотека сохранённых и текущих игр с рассчитанными итогами.</summary>
public sealed class GameLibrary(IGameStore store, GameSaver saver, TimeProvider time)
{
    private readonly object sync = new();
    private readonly SemaphoreSlim loadAndDeleteGate = new(1, 1);
    private readonly Dictionary<Guid, GameLibraryEntry> games = new();
    private bool loaded;
    private Guid? deleting;
    private int unreadableCount;

    public ImmutableArray<GameLibraryEntry> Games
    {
        get
        {
            lock (sync)
            {
                return [.. games.Values.OrderByDescending(item => item.Game.CreatedAt).ThenBy(item => item.Game.Id)];
            }
        }
    }

    public int UnreadableCount
    {
        get
        {
            lock (sync)
            {
                return unreadableCount;
            }
        }
    }

    public Game? LastUnfinished =>
        Games.FirstOrDefault(item => item.Summary.Status == GameStatus.InProgress)?.Game;

    public event EventHandler? GamesChanged;

    public async Task LoadAsync(CancellationToken ct = default)
    {
        await loadAndDeleteGate.WaitAsync(ct);
        try
        {
            if (loaded)
            {
                return;
            }

            var result = await Task.Run(() => store.LoadAllAsync(ct), ct);
            var entries = result.Games.Select(game => new GameLibraryEntry(game, GameCalculator.Calculate(game))).ToArray();
            lock (sync)
            {
                foreach (var entry in entries)
                {
                    games.TryAdd(entry.Game.Id, entry);
                }

                unreadableCount = result.UnreadableFiles.Length;
                loaded = true;
            }
        }
        finally
        {
            loadAndDeleteGate.Release();
        }

        GamesChanged?.Invoke(this, EventArgs.Empty);
    }

    public Game? Get(Guid id)
    {
        lock (sync)
        {
            return games.GetValueOrDefault(id)?.Game;
        }
    }

    public Game Create(IReadOnlyList<GamePlayer> players, int firstDealer)
    {
        var game = GameFactory.Create(players, firstDealer, time);
        var entry = new GameLibraryEntry(game, GameCalculator.Calculate(game));
        lock (sync)
        {
            saver.Enqueue(game);
            games.Add(game.Id, entry);
        }

        GamesChanged?.Invoke(this, EventArgs.Empty);
        return game;
    }

    public void Update(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        var entry = new GameLibraryEntry(game, GameCalculator.Calculate(game));
        lock (sync)
        {
            if (!games.ContainsKey(game.Id))
            {
                throw new KeyNotFoundException("Игры нет в списке.");
            }

            if (deleting == game.Id)
            {
                throw new InvalidOperationException("Игра удаляется.");
            }

            saver.Enqueue(game);
            games[game.Id] = entry;
        }

        GamesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<bool> Delete(Guid id, CancellationToken ct = default)
    {
        await loadAndDeleteGate.WaitAsync(ct);
        try
        {
            lock (sync)
            {
                if (!games.ContainsKey(id))
                {
                    return false;
                }

                deleting = id;
            }

            await saver.DeleteAsync(id, ct);
            lock (sync)
            {
                games.Remove(id);
            }
        }
        finally
        {
            lock (sync)
            {
                deleting = null;
            }

            loadAndDeleteGate.Release();
        }

        GamesChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
