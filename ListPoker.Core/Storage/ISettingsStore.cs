using ListPoker.Core.Model;

namespace ListPoker.Core.Storage;

public interface ISettingsStore
{
    Task<Settings> LoadAsync(CancellationToken ct = default);
    Task SaveAsync(Settings settings, CancellationToken ct = default);
}
