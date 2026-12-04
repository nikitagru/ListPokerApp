using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using ListPoker.Core.Model;
using ListPoker.Core.Storage;
using ListPoker.Core.Tests.Calculation;

namespace ListPoker.Core.Tests.Storage;

public sealed class JsonFileStoreTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("listpoker-store-");

    [Fact]
    public async Task Game_round_trips_in_version_one_format()
    {
        var players = new[]
        {
            new GamePlayer("Анна", Guid.Parse("c3b92916-cdb1-4878-bebb-230d46f42001")),
            new GamePlayer("Борис", Guid.Parse("c3b92916-cdb1-4878-bebb-230d46f42002")),
            new GamePlayer("Вика", Guid.Parse("c3b92916-cdb1-4878-bebb-230d46f42003")),
        };
        var game = GameScript.NewGame().Enter(0, close: true, "0/0", "0/1", "0/0")
            .Enter(1, close: false, "1/", "/", "/") with
        {
            Id = Guid.Parse("6da97757-c8da-4a14-9f35-0111f3352c50"),
            Players = [.. players],
        };
        IGameStore store = new JsonFileStore(root.FullName);

        await store.SaveAsync(game);
        var actual = await File.ReadAllTextAsync(GamePath(game.Id));
        var expected = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "TestData", "game-v1.json"));
        JsonNode.DeepEquals(JsonNode.Parse(actual), JsonNode.Parse(expected)).Should().BeTrue();
        actual.Should().Contain("\n  \"formatVersion\": 1");

        var loaded = await store.LoadAllAsync();
        loaded.Games.Should().Equal(game);
        loaded.UnreadableFiles.Should().BeEmpty();

        var updated = game.WithEntry(1, 0, entry => entry with { Bid = 2 });
        await store.SaveAsync(updated);
        (await store.LoadAllAsync()).Games.Should().Equal(updated);
    }

    [Fact]
    public async Task Finished_early_game_preserves_partial_values_and_completion_time()
    {
        var game = GameScript.NewGame().Enter(0, close: true, "0/0", "0/1", "0/0")
            .Enter(1, close: false, "1/1", "0/", "0/") with { FinishedEarly = true };
        game = game with { FinishedAt = game.CreatedAt.AddHours(1) };
        var store = new JsonFileStore(root.FullName);

        await store.SaveAsync(game);

        var loaded = (await store.LoadAllAsync()).Games.Should().ContainSingle().Which;
        loaded.Should().Be(game);
        loaded.FinishedAt.Should().BeExactly(game.FinishedAt!.Value);
    }

    [Fact]
    public async Task Players_and_settings_round_trip_and_missing_files_use_defaults()
    {
        var store = new JsonFileStore(Path.Combine(root.FullName, "data"));
        IPlayerStore playerStore = store;
        ISettingsStore settingsStore = store;
        (await store.LoadAllAsync()).Games.Should().BeEmpty();
        (await playerStore.LoadAsync()).Should().BeEmpty();
        (await settingsStore.LoadAsync()).Should().Be(Settings.Default);

        ImmutableArray<Player> players = [new(Guid.NewGuid(), "Анна"), new(Guid.NewGuid(), "Дима")];
        var settings = new Settings(125, 4, new WindowBounds(-20, 15, 1700, 980, true));
        await playerStore.SaveAsync(players);
        await settingsStore.SaveAsync(settings);

        (await playerStore.LoadAsync()).Should().Equal(players);
        (await settingsStore.LoadAsync()).Should().Be(settings);

        await playerStore.SaveAsync([]);
        await settingsStore.SaveAsync(Settings.Default);
        (await playerStore.LoadAsync()).Should().BeEmpty();
        (await settingsStore.LoadAsync()).Should().Be(Settings.Default);
    }

    [Fact]
    public async Task Malformed_games_are_reported_unchanged_and_temp_files_are_ignored()
    {
        var game = GameScript.NewGame();
        var store = new JsonFileStore(root.FullName);
        await store.SaveAsync(game);
        var brokenPath = GamePath(Guid.NewGuid());
        var tempPath = GamePath(Guid.NewGuid()) + ".tmp";
        await File.WriteAllTextAsync(brokenPath, "{ broken");
        await File.WriteAllTextAsync(tempPath, "{ incomplete");

        var result = await store.LoadAllAsync();

        result.Games.Should().Equal(game);
        result.UnreadableFiles.Should().Equal(brokenPath);
        (await File.ReadAllTextAsync(brokenPath)).Should().Be("{ broken");
        (await File.ReadAllTextAsync(tempPath)).Should().Be("{ incomplete");
    }

    [Theory]
    [InlineData("version")]
    [InlineData("missing version")]
    [InlineData("missing players")]
    [InlineData("too few players")]
    [InlineData("dealer")]
    [InlineData("round count")]
    [InlineData("cards")]
    [InlineData("numeric stage")]
    [InlineData("wrong stage")]
    [InlineData("entry count")]
    [InlineData("null entry")]
    [InlineData("bad bid")]
    [InlineData("bad tricks")]
    [InlineData("dealer dark")]
    [InlineData("final not dark")]
    [InlineData("closed after open")]
    [InlineData("closed missing bid")]
    [InlineData("closed missing tricks")]
    [InlineData("closed bid sum")]
    [InlineData("closed trick sum")]
    public async Task Invalid_game_snapshot_is_reported_with_its_path(string defect)
    {
        var game = GameScript.NewGame().Enter(0, close: true, "0/0", "0/1", "0/0");
        var store = new JsonFileStore(root.FullName);
        await store.SaveAsync(game);
        var path = GamePath(game.Id);
        var file = JsonNode.Parse(await File.ReadAllTextAsync(path))!.AsObject();
        DamageGameFile(file, defect);
        var invalid = file.ToJsonString();
        await File.WriteAllTextAsync(path, invalid);

        var result = await store.LoadAllAsync();

        result.Games.Should().BeEmpty();
        result.UnreadableFiles.Should().Equal(path);
        (await File.ReadAllTextAsync(path)).Should().Be(invalid);
    }

    [Fact]
    public async Task Save_refuses_to_replace_an_unreadable_game()
    {
        var game = GameScript.NewGame();
        var store = new JsonFileStore(root.FullName);
        await store.SaveAsync(game);
        var path = GamePath(game.Id);
        await File.WriteAllTextAsync(path, "{ incomplete");

        await FluentActions.Awaiting(() => store.SaveAsync(game)).Should().ThrowAsync<JsonException>();

        (await File.ReadAllTextAsync(path)).Should().Be("{ incomplete");
        File.Exists(path + ".tmp").Should().BeFalse();
    }

    [Fact]
    public async Task Wrong_game_filename_is_reported_and_left_in_place()
    {
        var game = GameScript.NewGame();
        var store = new JsonFileStore(root.FullName);
        await store.SaveAsync(game);
        var misplaced = GamePath(Guid.NewGuid());
        File.Move(GamePath(game.Id), misplaced);

        var result = await store.LoadAllAsync();

        result.Games.Should().BeEmpty();
        result.UnreadableFiles.Should().Equal(misplaced);
        File.Exists(misplaced).Should().BeTrue();
    }

    [Fact]
    public async Task Unknown_players_and_settings_versions_are_reported_to_caller()
    {
        var store = new JsonFileStore(root.FullName);
        IPlayerStore playerStore = store;
        ISettingsStore settingsStore = store;
        await File.WriteAllTextAsync(Path.Combine(root.FullName, "players.json"), """{"formatVersion":2,"players":[]}""");
        await File.WriteAllTextAsync(Path.Combine(root.FullName, "settings.json"),
            """{"formatVersion":2,"tableScale":100,"statsPlayerCount":null,"window":null}""");

        await FluentActions.Awaiting(() => playerStore.LoadAsync()).Should().ThrowAsync<JsonException>();
        await FluentActions.Awaiting(() => settingsStore.LoadAsync()).Should().ThrowAsync<JsonException>();
    }

    [Fact]
    public async Task Delete_removes_only_the_requested_game_and_can_be_repeated()
    {
        var game = GameScript.NewGame();
        var other = GameScript.NewGame();
        var store = new JsonFileStore(root.FullName);
        await store.DeleteAsync(game.Id);
        await store.SaveAsync(game);
        await store.SaveAsync(other);

        await store.DeleteAsync(game.Id);
        await store.DeleteAsync(game.Id);

        (await store.LoadAllAsync()).Games.Should().Equal(other);
        File.Exists(GamePath(game.Id)).Should().BeFalse();
    }

    public void Dispose() => root.Delete(recursive: true);

    private string GamePath(Guid id) => Path.Combine(root.FullName, "games", $"{id:D}.json");

    private static void DamageGameFile(JsonObject file, string defect)
    {
        var rounds = file["rounds"]!.AsArray();
        var first = rounds[0]!.AsObject();
        var entries = first["entries"]!.AsArray();
        switch (defect)
        {
            case "version": file["formatVersion"] = 2; break;
            case "missing version": file.Remove("formatVersion"); break;
            case "missing players": file.Remove("players"); break;
            case "too few players": file["players"]!.AsArray().RemoveAt(0); break;
            case "dealer": file["firstDealerIndex"] = 3; break;
            case "round count": rounds.RemoveAt(rounds.Count - 1); break;
            case "cards": first["cards"] = 2; break;
            case "numeric stage": first["stage"] = 0; break;
            case "wrong stage": first["stage"] = "Plateau"; break;
            case "entry count": entries.RemoveAt(0); break;
            case "null entry": entries[0] = null; break;
            case "bad bid": entries[0]!["bid"] = -1; break;
            case "bad tricks": entries[0]!["tricks"] = 2; break;
            case "dealer dark": entries[0]!["dark"] = true; break;
            case "final not dark": rounds[^1]!["entries"]![0]!["dark"] = false; break;
            case "closed after open":
                first["closed"] = false;
                rounds[1]!["closed"] = true;
                rounds[1]!["entries"] = JsonNode.Parse("""
                    [{"bid":0,"tricks":0,"dark":false},{"bid":0,"tricks":2,"dark":false},{"bid":0,"tricks":0,"dark":false}]
                    """);
                break;
            case "closed missing bid": entries[0]!["bid"] = null; break;
            case "closed missing tricks": entries[0]!["tricks"] = null; break;
            case "closed bid sum": entries[0]!["bid"] = 1; break;
            case "closed trick sum": entries[0]!["tricks"] = 1; break;
            default: throw new ArgumentOutOfRangeException(nameof(defect));
        }
    }
}
