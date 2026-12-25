using System.Collections.Immutable;

namespace ListPoker.Core.Statistics;

/// <summary>Игра в истории игрока. Имена соперников на момент создания игры, в порядке рассадки.</summary>
public sealed record PlayerGame(
    Guid GameId,
    DateTimeOffset CreatedAt,
    ImmutableArray<string> Opponents,
    int Place,
    int Score);
