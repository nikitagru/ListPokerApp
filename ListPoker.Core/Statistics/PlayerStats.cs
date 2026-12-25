using ListPoker.Core.Model;

namespace ListPoker.Core.Statistics;

/// <summary>Статистика постоянного игрока. Доли лежат в диапазоне 0–1, без игр они не определены.
/// Места и очки сравниваются только для партий с одинаковым числом игроков.</summary>
public sealed record PlayerStats(
    Player Player,
    int Games,
    int Wins,
    double? WinRate,
    double? BidAccuracy,
    int VoluntaryDarkBids,
    double? AveragePlace,
    double? AverageScore,
    int? BestScore,
    int? WorstScore);
