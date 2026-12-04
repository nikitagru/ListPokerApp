using ListPoker.Core.Model;
using ListPoker.Core.Services;
using ListPoker.Core.Storage;

namespace ListPoker.Core.Tests.Services;

public class SettingsServiceTests
{
    [Theory]
    [InlineData(int.MinValue, 75)]
    [InlineData(75, 75)]
    [InlineData(112, 100)]
    [InlineData(113, 125)]
    [InlineData(175, 175)]
    [InlineData(200, 200)]
    [InlineData(int.MaxValue, 200)]
    public async Task Scale_is_clamped_and_rounded_to_the_nearest_step(int requested, int expected)
    {
        var store = new SettingsStore();
        var settings = new SettingsService(store);

        await settings.Update(current => current with { TableScale = requested });

        settings.Scale.Should().Be(expected);
        settings.Current.TableScale.Should().Be(expected);
        store.Snapshot.TableScale.Should().Be(expected);
    }

    [Fact]
    public async Task Loads_and_normalizes_scale_without_writing_unchanged_settings()
    {
        var window = new WindowBounds(-20, 10, 1700, 980, false);
        var store = new SettingsStore { Snapshot = new Settings(124, 3, window) };
        var service = new SettingsService(store);
        await service.LoadAsync();
        service.Current.Should().Be(new Settings(125, 3, window));

        await service.Update(current => current with { TableScale = 126 });
        store.SaveCalls.Should().Be(0);
        await service.Update(current => current with { StatsPlayerCount = 5 });
        store.Snapshot.Should().Be(new Settings(125, 5, window));
        store.SaveCalls.Should().Be(1);
    }

    [Fact]
    public async Task Failed_save_leaves_published_settings_unchanged()
    {
        var store = new SettingsStore { Fail = true };
        var service = new SettingsService(store);

        await FluentActions.Awaiting(() => service.Update(settings => settings with { TableScale = 125 }))
            .Should().ThrowAsync<IOException>();

        service.Current.Should().Be(Settings.Default);
        store.Fail = false;
        await service.Update(settings => settings with { TableScale = 125 });
        service.Scale.Should().Be(125);
    }

    private sealed class SettingsStore : ISettingsStore
    {
        public Settings Snapshot { get; set; } = Settings.Default;
        public int SaveCalls { get; private set; }
        public bool Fail { get; set; }

        public Task<Settings> LoadAsync(CancellationToken ct = default) => Task.FromResult(Snapshot);

        public Task SaveAsync(Settings settings, CancellationToken ct = default)
        {
            SaveCalls++;
            if (Fail)
            {
                return Task.FromException(new IOException("disk full"));
            }

            Snapshot = settings;
            return Task.CompletedTask;
        }
    }
}
