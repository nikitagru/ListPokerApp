using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ListPoker.Core.Model;

namespace ListPoker.Core.Storage;

/// <summary>Файлы игр, игроков и настроек в заданной папке приложения.</summary>
public sealed class JsonFileStore : IGameStore, IPlayerStore, ISettingsStore
{
    private const int FormatVersion = 1;
    private static readonly ListPokerJsonContext Json = ListPokerJsonContext.Default;
    private readonly string rootDirectory;
    private readonly string gamesDirectory;

    public JsonFileStore(string rootDirectory)
    {
        this.rootDirectory = Path.GetFullPath(rootDirectory);
        gamesDirectory = Path.Combine(this.rootDirectory, "games");
    }

    public async Task<GameLoadResult> LoadAllAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        string[] paths;
        try
        {
            paths = Directory.GetFiles(gamesDirectory, "*.json");
        }
        catch (DirectoryNotFoundException)
        {
            return new GameLoadResult([], []);
        }

        var games = ImmutableArray.CreateBuilder<Game>();
        var unreadableFiles = ImmutableArray.CreateBuilder<string>();
        foreach (var path in paths)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                games.Add(await ReadGameAsync(path, ct).ConfigureAwait(false));
            }
            catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException)
            {
                unreadableFiles.Add(path);
            }
        }

        return new GameLoadResult(games.ToImmutable(), unreadableFiles.ToImmutable());
    }

    public Task SaveAsync(Game game, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        ct.ThrowIfCancellationRequested();
        GameFileValidation.Validate(game);
        Directory.CreateDirectory(gamesDirectory);
        var path = GamePath(game.Id);
        var file = GameFile.FromGame(FormatVersion, game);
        return AtomicFile.WriteAsync(path, async stream =>
        {
            try
            {
                await ReadGameAsync(path, ct).ConfigureAwait(false);
            }
            catch (FileNotFoundException)
            {
                // У новой игры файла ещё нет.
            }

            await JsonSerializer.SerializeAsync(stream, file, Json.GameFile, ct).ConfigureAwait(false);
        }, ct);
    }

    public Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            File.Delete(GamePath(id));
        }
        catch (DirectoryNotFoundException)
        {
            // Папка появится при первом сохранении.
        }

        return Task.CompletedTask;
    }

    async Task<ImmutableArray<Player>> IPlayerStore.LoadAsync(CancellationToken ct)
    {
        var file = await ReadIfPresentAsync(Path.Combine(rootDirectory, "players.json"), Json.PlayersFile, ct)
            .ConfigureAwait(false);
        if (file is null)
        {
            return [];
        }

        if (file.Players.IsDefault || file.Players.Any(player => player is null || player.Name is null))
        {
            throw new JsonException("Некорректный список игроков.");
        }

        return file.Players;
    }

    Task IPlayerStore.SaveAsync(ImmutableArray<Player> players, CancellationToken ct) =>
        WriteAsync("players.json", new PlayersFile(FormatVersion, players), Json.PlayersFile, ct);

    async Task<Settings> ISettingsStore.LoadAsync(CancellationToken ct)
    {
        var file = await ReadIfPresentAsync(Path.Combine(rootDirectory, "settings.json"), Json.SettingsFile, ct)
            .ConfigureAwait(false);
        return file?.ToSettings() ?? Settings.Default;
    }

    Task ISettingsStore.SaveAsync(Settings settings, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return WriteAsync("settings.json",
            new SettingsFile(FormatVersion, settings.TableScale, settings.StatsPlayerCount, settings.Window),
            Json.SettingsFile, ct);
    }

    private string GamePath(Guid id) => Path.Combine(gamesDirectory, $"{id:D}.json");

    private Task WriteAsync<T>(string name, T file, JsonTypeInfo<T> type, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Directory.CreateDirectory(rootDirectory);
        return AtomicFile.WriteAsync(Path.Combine(rootDirectory, name),
            stream => JsonSerializer.SerializeAsync(stream, file, type, ct), ct);
    }

    private static async Task<Game> ReadGameAsync(string path, CancellationToken ct)
    {
        var file = await ReadAsync(path, Json.GameFile, ct).ConfigureAwait(false);
        var game = file.ToGame();
        if (Path.GetFileName(path) != $"{game.Id:D}.json")
        {
            throw new JsonException("Имя файла не соответствует идентификатору игры.");
        }

        GameFileValidation.Validate(game);
        return game;
    }

    private static async Task<T?> ReadIfPresentAsync<T>(string path, JsonTypeInfo<T> type, CancellationToken ct)
        where T : class, IVersionedFile
    {
        try
        {
            return await ReadAsync(path, type, ct).ConfigureAwait(false);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static async Task<T> ReadAsync<T>(string path, JsonTypeInfo<T> type, CancellationToken ct)
        where T : class, IVersionedFile
    {
        ct.ThrowIfCancellationRequested();
        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, bufferSize: 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var file = await JsonSerializer.DeserializeAsync(stream, type, ct).ConfigureAwait(false);
        if (file?.FormatVersion != FormatVersion)
        {
            throw new JsonException("Неизвестная версия формата файла.");
        }

        return file;
    }
}
