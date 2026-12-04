using System.Collections.Immutable;
using ListPoker.Core.Model;

namespace ListPoker.Core.Storage;

public interface IPlayerStore
{
    Task<ImmutableArray<Player>> LoadAsync(CancellationToken ct = default);
    Task SaveAsync(ImmutableArray<Player> players, CancellationToken ct = default);
}
