using ListPoker.Core.Model;

namespace ListPokerApp.Controls.ScoreTable;

/// <summary>Зона ячейки под указателем.</summary>
public enum TableHitZone
{
    Cell,

    /// <summary>Значок ● в ячейке «З» — переключение «в тёмную».</summary>
    DarkMark,
}

/// <summary>Ячейка тела под указателем. Для подстолбцов ввода содержит адрес в сессии.</summary>
public readonly record struct TableHit(int Row, int Player, PlayerColumn Column, TableHitZone Zone)
{
    public CellRef? InputCell => Column switch
    {
        PlayerColumn.Bid => new(Row, Player, CellKind.Bid),
        PlayerColumn.Tricks => new(Row, Player, CellKind.Tricks),
        _ => null,
    };
}

public enum EditButton { Apply, Cancel }
