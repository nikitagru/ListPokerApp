using System.Collections.Immutable;
using ListPoker.Core.Model;
using ListPoker.Core.Storage;

namespace ListPoker.Core.Services;

public sealed record PlayerDirectoryResult<T>(T? Value, string? Message = null)
{
    public bool IsAccepted => Message is null;

    internal static PlayerDirectoryResult<T> Reject(string message) => new(default, message);
}

/// <summary>Постоянные игроки. Изменения публикуются после сохранения списка.</summary>
public sealed class PlayerDirectory(IPlayerStore store)
{
    private const string DuplicateName = "Игрок с таким именем уже есть";
    private const string UnknownPlayer = "Игрок не найден";
    private static readonly string InvalidName = $"Имя должно содержать от 1 до {Player.MaxNameLength} символов";
    private static readonly StringComparer NameComparer = StringComparer.OrdinalIgnoreCase;
    private readonly SemaphoreSlim gate = new(1, 1);

    public ImmutableArray<Player> Players { get; private set; } = [];

    public event EventHandler? PlayersChanged;

    public async Task LoadAsync(CancellationToken ct = default)
    {
        await gate.WaitAsync(ct);
        try
        {
            var loaded = await Task.Run(() => store.LoadAsync(ct), ct);
            if (Players.SequenceEqual(loaded))
            {
                return;
            }

            Players = loaded;
        }
        finally
        {
            gate.Release();
        }

        PlayersChanged?.Invoke(this, EventArgs.Empty);
    }

    public Player? FindByName(string? name)
    {
        var trimmed = name?.Trim();
        return Players.FirstOrDefault(player => NameComparer.Equals(player.Name, trimmed));
    }

    public Task<PlayerDirectoryResult<Player>> Add(string? name, CancellationToken ct = default) =>
        ChangeAsync(players =>
        {
            if (!TryNormalizeName(name, out var trimmed))
            {
                return PlayerDirectoryResult<Player>.Reject(InvalidName);
            }

            if (players.Any(player => NameComparer.Equals(player.Name, trimmed)))
            {
                return PlayerDirectoryResult<Player>.Reject(DuplicateName);
            }

            var added = new Player(Guid.NewGuid(), trimmed);
            players.Add(added);
            return new PlayerDirectoryResult<Player>(added);
        }, ct);

    public Task<PlayerDirectoryResult<Player>> Rename(Guid id, string? name, CancellationToken ct = default) =>
        ChangeAsync(players =>
        {
            var index = IndexOf(players, id);
            if (index < 0)
            {
                return PlayerDirectoryResult<Player>.Reject(UnknownPlayer);
            }

            if (!TryNormalizeName(name, out var trimmed))
            {
                return PlayerDirectoryResult<Player>.Reject(InvalidName);
            }

            if (players.Any(player => player.Id != id && NameComparer.Equals(player.Name, trimmed)))
            {
                return PlayerDirectoryResult<Player>.Reject(DuplicateName);
            }

            var renamed = players[index] with { Name = trimmed };
            players[index] = renamed;
            return new PlayerDirectoryResult<Player>(renamed);
        }, ct);

    public Task<PlayerDirectoryResult<Player>> Delete(Guid id, CancellationToken ct = default) =>
        ChangeAsync(players =>
        {
            var index = IndexOf(players, id);
            if (index < 0)
            {
                return PlayerDirectoryResult<Player>.Reject(UnknownPlayer);
            }

            var deleted = players[index];
            players.RemoveAt(index);
            return new PlayerDirectoryResult<Player>(deleted);
        }, ct);

    /// <summary>Возвращает снимки игроков для новой игры в порядке рассадки.</summary>
    public Task<PlayerDirectoryResult<ImmutableArray<GamePlayer>>> EnsurePlayers(
        IReadOnlyList<string?> names, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(names);
        var requested = names.ToArray();
        return ChangeAsync(players =>
        {
            var seen = new HashSet<string>(NameComparer);
            var seats = ImmutableArray.CreateBuilder<GamePlayer>(requested.Length);
            foreach (var name in requested)
            {
                if (!TryNormalizeName(name, out var trimmed))
                {
                    return PlayerDirectoryResult<ImmutableArray<GamePlayer>>.Reject(InvalidName);
                }

                if (!seen.Add(trimmed))
                {
                    return PlayerDirectoryResult<ImmutableArray<GamePlayer>>.Reject("Имена в одной игре не должны повторяться");
                }

                var player = players.FirstOrDefault(candidate => NameComparer.Equals(candidate.Name, trimmed));
                if (player is null)
                {
                    player = new Player(Guid.NewGuid(), trimmed);
                    players.Add(player);
                }

                seats.Add(new GamePlayer(player.Name, player.Id));
            }

            return new PlayerDirectoryResult<ImmutableArray<GamePlayer>>(seats.MoveToImmutable());
        }, ct);
    }

    private async Task<PlayerDirectoryResult<T>> ChangeAsync<T>(
        Func<ImmutableArray<Player>.Builder, PlayerDirectoryResult<T>> change, CancellationToken ct)
    {
        PlayerDirectoryResult<T> result;
        await gate.WaitAsync(ct);
        try
        {
            var players = Players.ToBuilder();
            result = change(players);
            if (!result.IsAccepted || Players.SequenceEqual(players))
            {
                return result;
            }

            var snapshot = players.ToImmutable();
            await store.SaveAsync(snapshot, ct);
            Players = snapshot;
        }
        finally
        {
            gate.Release();
        }

        PlayersChanged?.Invoke(this, EventArgs.Empty);
        return result;
    }

    private static bool TryNormalizeName(string? name, out string trimmed)
    {
        trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length is >= 1 and <= Player.MaxNameLength;
    }

    private static int IndexOf(ImmutableArray<Player>.Builder players, Guid id)
    {
        for (var index = 0; index < players.Count; index++)
        {
            if (players[index].Id == id)
            {
                return index;
            }
        }

        return -1;
    }
}
