using System.Collections.Immutable;
using ListPoker.Core.Model;

namespace ListPoker.Core.Storage;

/// <summary>Загруженные игры и полные пути к файлам, которые не удалось прочитать.</summary>
public sealed record GameLoadResult(ImmutableArray<Game> Games, ImmutableArray<string> UnreadableFiles);

public interface IGameStore
{
    Task<GameLoadResult> LoadAllAsync(CancellationToken ct = default);
    Task SaveAsync(Game game, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
