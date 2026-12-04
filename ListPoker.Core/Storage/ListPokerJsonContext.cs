using System.Collections.Immutable;
using System.Text.Json.Serialization;
using ListPoker.Core.Model;

namespace ListPoker.Core.Storage;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    RespectRequiredConstructorParameters = true,
    Converters = [typeof(RoundStageJsonConverter)])]
[JsonSerializable(typeof(GameFile))]
[JsonSerializable(typeof(PlayersFile))]
[JsonSerializable(typeof(SettingsFile))]
internal sealed partial class ListPokerJsonContext : JsonSerializerContext;

internal sealed class RoundStageJsonConverter()
    : JsonStringEnumConverter<RoundStage>(namingPolicy: null, allowIntegerValues: false);

internal interface IVersionedFile
{
    int FormatVersion { get; }
}

internal sealed record GameFile(
    int FormatVersion,
    Guid Id,
    DateTimeOffset CreatedAt,
    DateTimeOffset? FinishedAt,
    bool FinishedEarly,
    ImmutableArray<GamePlayer> Players,
    int FirstDealerIndex,
    ImmutableArray<Round> Rounds) : IVersionedFile
{
    public Game ToGame() => new(Id, CreatedAt, FinishedAt, FinishedEarly, Players, FirstDealerIndex, Rounds);

    public static GameFile FromGame(int version, Game game) =>
        new(version, game.Id, game.CreatedAt, game.FinishedAt, game.FinishedEarly, game.Players,
            game.FirstDealerIndex, game.Rounds);
}

internal sealed record PlayersFile(int FormatVersion, ImmutableArray<Player> Players) : IVersionedFile;

internal sealed record SettingsFile(
    int FormatVersion, int TableScale, int? StatsPlayerCount, WindowBounds? Window) : IVersionedFile
{
    public Settings ToSettings() => new(TableScale, StatsPlayerCount, Window);
}
