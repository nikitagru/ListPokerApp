using System.Collections.Immutable;
using ListPoker.Core.Model;
using ListPoker.Core.Rules;

namespace ListPoker.Core.Table;

public enum TableRowKind { Future, Active, Closed, Editing, Partial }

public sealed record TableHeader(string Name, bool IsDealer, bool IsLeader, bool IsWinner);

public sealed record TableTotal(string Score, string Place, bool IsNegative);

/// <summary>Содержимое подстолбца. Text уже учитывает буфер ввода и подставленный остаток.</summary>
public sealed record TableCell(string Text, TableRowKind Kind, bool IsDealerBlock)
{
    public bool IsFocused { get; init; }
    public bool HasError { get; init; }
    public bool IsDark { get; init; }
    public bool CanToggleDark { get; init; }
    public int? ForbiddenBid { get; init; }
    public int? QueueNumber { get; init; }
    public int? SuggestedValue { get; init; }
    public int? EntryBuffer { get; init; }
    public BidOutcome? Outcome { get; init; }
    public string? Explanation { get; init; }
    public bool IsNegative { get; init; }
    public bool ScoreChanged { get; init; }
}

public sealed record PlayerCells(TableCell Bid, TableCell Tricks, TableCell Points, TableCell Score);

public sealed record TableRow(
    int Number, int Cards, string DealerName, RoundStage Stage, bool HasStageBoundary,
    TableRowKind Kind, ImmutableArray<PlayerCells> Players)
{
    public bool IsFinalPlateau => Stage == RoundStage.FinalPlateau;
    public bool ShowActiveMarker => Kind == TableRowKind.Active;
    public bool ShowEditIcon => Kind == TableRowKind.Editing;
    public bool ShowEditButtons => Kind == TableRowKind.Editing;
}

/// <param name="EarlyFinishAfterRound">Номер последней закрытой раздачи, начиная с 1, для линии досрочного завершения.</param>
/// <param name="Headers">Заголовки в порядке рассадки.</param>
/// <param name="Rows">Все раздачи, включая будущие.</param>
/// <param name="Totals">Значения строк «Счёт» и «Место» в порядке рассадки.</param>
public sealed record TableState(
    ImmutableArray<TableHeader> Headers, ImmutableArray<TableRow> Rows,
    ImmutableArray<TableTotal> Totals, int? EarlyFinishAfterRound)
{
    public CellRef? Focus { get; init; }
    public bool IsFinishedEarly => EarlyFinishAfterRound.HasValue;
}
