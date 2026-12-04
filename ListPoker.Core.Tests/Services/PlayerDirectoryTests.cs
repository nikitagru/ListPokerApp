using System.Collections.Immutable;
using ListPoker.Core.Model;
using ListPoker.Core.Services;
using ListPoker.Core.Storage;

namespace ListPoker.Core.Tests.Services;

public class PlayerDirectoryTests
{
    [Fact]
    public async Task Names_are_trimmed_and_unique_regardless_of_case()
    {
        var store = new PlayersStore();
        var directory = new PlayerDirectory(store);
        var changes = 0;
        directory.PlayersChanged += (_, _) => changes++;

        var anna = (await directory.Add("  Анна ")).Value!;
        anna.Name.Should().Be("Анна");
        (await directory.Add("АННА")).IsAccepted.Should().BeFalse();
        directory.FindByName("  анна").Should().Be(anna);

        var boris = (await directory.Add("Борис")).Value!;
        (await directory.Rename(boris.Id, "АнНА")).IsAccepted.Should().BeFalse();
        var renamed = (await directory.Rename(anna.Id, " АННА ")).Value!;
        renamed.Should().Be(new Player(anna.Id, "АННА"));
        (await directory.Rename(anna.Id, "АННА")).IsAccepted.Should().BeTrue();

        (await directory.Delete(boris.Id)).IsAccepted.Should().BeTrue();
        (await directory.Delete(boris.Id)).IsAccepted.Should().BeFalse();
        directory.Players.Should().Equal(renamed);
        store.Snapshot.Should().Equal(directory.Players);
        changes.Should().Be(4);
        store.SaveCalls.Should().Be(4);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("123456789012345678901")]
    public async Task Invalid_names_are_rejected_without_writing(string? name)
    {
        var store = new PlayersStore();
        var directory = new PlayerDirectory(store);
        var result = await directory.Add(name);

        result.IsAccepted.Should().BeFalse();
        result.Message.Should().Contain("от 1 до 20");
        directory.Players.Should().BeEmpty();
        store.SaveCalls.Should().Be(0);
    }

    [Fact]
    public async Task Longest_name_is_accepted()
    {
        var directory = new PlayerDirectory(new PlayersStore());

        var result = await directory.Add(" 12345678901234567890 ");

        result.IsAccepted.Should().BeTrue();
        result.Value!.Name.Should().HaveLength(Player.MaxNameLength);
    }

    [Fact]
    public async Task Ensure_players_reuses_existing_ids_and_adds_new_players_in_one_save()
    {
        var anna = new Player(Guid.NewGuid(), "Анна");
        var store = new PlayersStore { Snapshot = [anna] };
        var directory = new PlayerDirectory(store);
        await directory.LoadAsync();

        var result = await directory.EnsurePlayers([" Борис ", "АННА", "Вика"]);

        result.IsAccepted.Should().BeTrue();
        result.Value.Select(seat => seat.Name).Should().Equal("Борис", "Анна", "Вика");
        result.Value[1].PlayerId.Should().Be(anna.Id);
        result.Value[0].PlayerId.Should().Be(directory.FindByName("Борис")!.Id);
        store.Snapshot.Should().HaveCount(3);
        store.SaveCalls.Should().Be(1);
        await directory.EnsurePlayers(["Вика", "Борис", "Анна"]);
        store.SaveCalls.Should().Be(1);
    }

    [Fact]
    public async Task Invalid_batch_or_failed_save_leaves_the_directory_unchanged()
    {
        var store = new PlayersStore();
        var directory = new PlayerDirectory(store);
        var changes = 0;
        directory.PlayersChanged += (_, _) => changes++;

        var result = await directory.EnsurePlayers(["Борис", "борис"]);
        result.IsAccepted.Should().BeFalse();
        directory.Players.Should().BeEmpty();
        store.SaveCalls.Should().Be(0);

        store.Fail = true;
        await FluentActions.Awaiting(() => directory.Add("Анна")).Should().ThrowAsync<IOException>();
        directory.Players.Should().BeEmpty();
        changes.Should().Be(0);
        store.Fail = false;
        (await directory.Add("Анна")).IsAccepted.Should().BeTrue();
    }

    private sealed class PlayersStore : IPlayerStore
    {
        public ImmutableArray<Player> Snapshot { get; set; } = [];
        public int SaveCalls { get; private set; }
        public bool Fail { get; set; }

        public Task<ImmutableArray<Player>> LoadAsync(CancellationToken ct = default) => Task.FromResult(Snapshot);

        public Task SaveAsync(ImmutableArray<Player> players, CancellationToken ct = default)
        {
            SaveCalls++;
            if (Fail)
            {
                return Task.FromException(new IOException("disk full"));
            }

            Snapshot = players;
            return Task.CompletedTask;
        }
    }
}
