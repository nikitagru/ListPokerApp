using ListPoker.Core.Model;
using ListPoker.Core.Storage;

namespace ListPoker.Core.Services;

/// <summary>Текущие настройки и их сохранение при изменении.</summary>
public sealed class SettingsService(ISettingsStore store)
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public Settings Current { get; private set; } = Settings.Default;
    public int Scale => Current.TableScale;

    public async Task LoadAsync(CancellationToken ct = default)
    {
        await gate.WaitAsync(ct);
        try
        {
            Current = Normalize(await Task.Run(() => store.LoadAsync(ct), ct));
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task Update(Func<Settings, Settings> change, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        await gate.WaitAsync(ct);
        try
        {
            var next = Normalize(change(Current));
            if (next != Current)
            {
                await store.SaveAsync(next, ct);
                Current = next;
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private static Settings Normalize(Settings settings)
    {
        var clamped = Math.Clamp(settings.TableScale, Settings.MinScale, Settings.MaxScale);
        var steps = (clamped - Settings.MinScale + Settings.ScaleStep / 2) / Settings.ScaleStep;
        return settings with { TableScale = Settings.MinScale + steps * Settings.ScaleStep };
    }
}
