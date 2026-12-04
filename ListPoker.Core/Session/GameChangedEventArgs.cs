using ListPoker.Core.Calculation;
using ListPoker.Core.Model;

namespace ListPoker.Core.Session;

/// <summary>Состояние сессии до и после действия пользователя.</summary>
public sealed class GameChangedEventArgs(
    Game previousGame,
    Game newGame,
    GameSummary previousSummary,
    GameSummary newSummary,
    bool isCommitted) : EventArgs
{
    public Game PreviousGame { get; } = previousGame;
    public Game NewGame { get; } = newGame;
    public GameSummary PreviousSummary { get; } = previousSummary;
    public GameSummary NewSummary { get; } = newSummary;
    public bool IsCommitted { get; } = isCommitted;
    public bool StatusChanged => PreviousSummary.Status != NewSummary.Status;
}
