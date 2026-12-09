using ListPoker.Core.Model;
using ListPoker.Core.Table;

namespace ListPokerApp.Controls.ScoreTable;

/// <summary>
/// Геометрия таблицы при заданном масштабе: размеры частей, столбцов и строк.
/// Каждая часть (<see cref="TablePart"/>) рисуется в своих координатах с началом в своём левом верхнем углу.
/// </summary>
/// <remarks>
/// Базовые размеры кратны 4, поэтому при любом масштабе из ряда 75–200% с шагом 25% все размеры — целые DIP.
/// Ширины не зависят от текста: длинные имена обрезаются, текст не измеряется.
/// </remarks>
public sealed class TableLayout
{
    /// <summary>Итоговые строки: «Счёт» и «Место».</summary>
    public const int FooterRowCount = 2;

    private readonly float[] _serviceX;
    private readonly float[] _serviceWidths;
    private readonly float[] _playerX;
    private readonly float[] _playerWidths;

    public TableLayout(int playerCount, int rowCount, int scalePercent, int? earlyFinishAfterRound = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(playerCount);
        ArgumentOutOfRangeException.ThrowIfNegative(rowCount);
        ArgumentOutOfRangeException.ThrowIfLessThan(scalePercent, Settings.MinScale);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(scalePercent, Settings.MaxScale);
        if (earlyFinishAfterRound < 0 || earlyFinishAfterRound > rowCount)
        {
            throw new ArgumentOutOfRangeException(nameof(earlyFinishAfterRound));
        }

        PlayerCount = playerCount;
        RowCount = rowCount;
        EarlyFinishAfterRound = earlyFinishAfterRound;
        ScalePercent = scalePercent;
        Scale = scalePercent / 100f;

        _serviceWidths = Scaled(TableTheme.ServiceWidths);
        _serviceX = Offsets(_serviceWidths);
        _playerWidths = Scaled(TableTheme.PlayerWidths);
        _playerX = Offsets(_playerWidths);

        SideWidth = _serviceWidths.Sum();
        BlockWidth = _playerWidths.Sum();
        HeaderNameHeight = TableTheme.HeaderNameHeight * Scale;
        HeaderColumnsHeight = TableTheme.HeaderColumnsHeight * Scale;
        RowHeight = TableTheme.RowHeight * Scale;
        FooterRowHeight = TableTheme.FooterRowHeight * Scale;
        FontSize = TableTheme.FontSize * Scale;
        SmallFontSize = TableTheme.SmallFontSize * Scale;
        CellPadding = TableTheme.CellPadding * Scale;
    }

    public int PlayerCount { get; }

    public int RowCount { get; }

    public int ScalePercent { get; }

    /// <summary>Коэффициент масштаба: 0.75–2.</summary>
    public float Scale { get; }

    public float FontSize { get; }

    /// <summary>Мелкий шрифт: номер очереди, отметки.</summary>
    public float SmallFontSize { get; }

    public float CellPadding { get; }

    /// <summary>Ширина служебных столбцов вместе.</summary>
    public float SideWidth { get; }

    /// <summary>Ширина блока одного игрока.</summary>
    public float BlockWidth { get; }

    public float HeaderNameHeight { get; }

    public float HeaderColumnsHeight { get; }

    public float RowHeight { get; }

    public float FooterRowHeight { get; }

    public float HeaderHeight => HeaderNameHeight + HeaderColumnsHeight;

    public float FooterHeight => FooterRowHeight * FooterRowCount;

    public float BodyWidth => BlockWidth * PlayerCount;

    public int? EarlyFinishAfterRound { get; }

    public float BodyHeight => RowHeight * (RowCount + (EarlyFinishAfterRound.HasValue ? 1 : 0));

    /// <summary>Размер всей таблицы — для PNG.</summary>
    public SizeF TotalSize => new(SideWidth + BodyWidth, HeaderHeight + BodyHeight + FooterHeight);

    /// <summary>Размер части в её собственных координатах.</summary>
    public SizeF PartSize(TablePart part) => part switch
    {
        TablePart.TopLeft => new(SideWidth, HeaderHeight),
        TablePart.Header => new(BodyWidth, HeaderHeight),
        TablePart.Side => new(SideWidth, BodyHeight),
        TablePart.Body => new(BodyWidth, BodyHeight),
        TablePart.BottomLeft => new(SideWidth, FooterHeight),
        TablePart.Footer => new(BodyWidth, FooterHeight),
        _ => throw new ArgumentOutOfRangeException(nameof(part)),
    };

    /// <summary>Положение левого верхнего угла части во всей таблице — для PNG, где части рисуются без сдвигов.</summary>
    public PointF PartOrigin(TablePart part) => part switch
    {
        TablePart.TopLeft => new(0, 0),
        TablePart.Header => new(SideWidth, 0),
        TablePart.Side => new(0, HeaderHeight),
        TablePart.Body => new(SideWidth, HeaderHeight),
        TablePart.BottomLeft => new(0, HeaderHeight + BodyHeight),
        TablePart.Footer => new(SideWidth, HeaderHeight + BodyHeight),
        _ => throw new ArgumentOutOfRangeException(nameof(part)),
    };

    public float ServiceColumnX(ServiceColumn column) => _serviceX[(int)column];

    public float ServiceColumnWidth(ServiceColumn column) => _serviceWidths[(int)column];

    /// <summary>Левый край блока игрока в координатах шапки, тела и итогов.</summary>
    public float BlockX(int player) => player * BlockWidth;

    public float PlayerColumnX(int player, PlayerColumn column) => BlockX(player) + _playerX[(int)column];

    public float PlayerColumnWidth(PlayerColumn column) => _playerWidths[(int)column];

    /// <summary>Верх строки раздачи в координатах служебных столбцов и тела.</summary>
    // Разделитель досрочного завершения занимает одну полосу высотой в строку.
    public float RowY(int row) => (row >= EarlyFinishAfterRound ? row + 1 : row) * RowHeight;

    /// <summary>Строка раздачи целиком в координатах тела — для прокрутки к ней.</summary>
    public RectF RowRect(int row) => new(0, RowY(row), BodyWidth, RowHeight);

    /// <summary>Ячейка игрока в координатах тела.</summary>
    public RectF CellRect(int row, int player, PlayerColumn column) =>
        new(PlayerColumnX(player, column), RowY(row), PlayerColumnWidth(column), RowHeight);

    public RectF CellRect(CellRef cell) =>
        CellRect(cell.Round, cell.Player, cell.Kind == CellKind.Bid ? PlayerColumn.Bid : PlayerColumn.Tricks);

    /// <summary>Служебная ячейка строки раздачи в координатах служебных столбцов.</summary>
    public RectF SideCell(int row, ServiceColumn column) =>
        new(ServiceColumnX(column), RowY(row), ServiceColumnWidth(column), RowHeight);

    /// <summary>Заголовок служебного столбца в координатах угла сверху (на всю высоту шапки).</summary>
    public RectF CornerCell(ServiceColumn column) =>
        new(ServiceColumnX(column), 0, ServiceColumnWidth(column), HeaderHeight);

    /// <summary>Имя игрока в координатах шапки.</summary>
    public RectF HeaderName(int player) => new(BlockX(player), 0, BlockWidth, HeaderNameHeight);

    /// <summary>Заголовок подстолбца в координатах шапки.</summary>
    public RectF HeaderColumn(int player, PlayerColumn column) =>
        new(PlayerColumnX(player, column), HeaderNameHeight, PlayerColumnWidth(column), HeaderColumnsHeight);

    /// <summary>Значение итоговой строки игрока (на весь блок) в координатах итогов.</summary>
    public RectF FooterCell(int footerRow, int player) =>
        new(BlockX(player), footerRow * FooterRowHeight, BlockWidth, FooterRowHeight);

    /// <summary>Подпись итоговой строки в координатах угла снизу.</summary>
    public RectF FooterLabel(int footerRow) => new(0, footerRow * FooterRowHeight, SideWidth, FooterRowHeight);

    /// <summary>Зона значка ● у правого края ячейки «З» в координатах тела — и для отрисовки, и для щелчка.</summary>
    public RectF DarkMarkRect(int row, int player)
    {
        var bid = CellRect(row, player, PlayerColumn.Bid);
        var width = SmallFontSize + CellPadding;
        return new RectF(bid.Right - width, bid.Y, width, bid.Height);
    }

    /// <summary>Ячейка тела под точкой в координатах тела; <c>null</c> — точка вне тела.</summary>
    public TableHit? HitTest(PointF point, TableState state)
    {
        if (point.X < 0 || point.X >= BodyWidth || RowAt(point.Y) is not { } row)
        {
            return null;
        }

        var player = Math.Min((int)(point.X / BlockWidth), PlayerCount - 1);
        var x = point.X - BlockX(player);
        var column = PlayerColumn.Bid;
        for (var index = _playerX.Length - 1; index > 0; index--)
        {
            if (x >= _playerX[index])
            {
                column = (PlayerColumn)index;
                break;
            }
        }

        var zone = column == PlayerColumn.Bid && state.Rows[row].Players[player].Bid.CanToggleDark
            && DarkMarkRect(row, player).Contains(point)
            ? TableHitZone.DarkMark
            : TableHitZone.Cell;
        return new TableHit(row, player, column, zone);
    }

    /// <summary>Кнопки правки занимают правый край закреплённого столбца «Сдаёт».</summary>
    public RectF EditButtonRect(int row, EditButton button)
    {
        var width = 24 * Scale;
        return new RectF(SideWidth - (button == EditButton.Apply ? 2 : 1) * width, RowY(row), width, RowHeight);
    }

    public (int Row, EditButton Button)? HitTestEditButton(PointF point, TableState state)
    {
        if (RowAt(point.Y) is not { } row || !state.Rows[row].ShowEditButtons || point.X >= SideWidth)
        {
            return null;
        }

        if (point.X < EditButtonRect(row, EditButton.Apply).Left)
        {
            return null;
        }
        return (row, point.X < EditButtonRect(row, EditButton.Cancel).Left ? EditButton.Apply : EditButton.Cancel);
    }

    private int? RowAt(float y)
    {
        if (y < 0 || y >= BodyHeight) return null;
        var slot = (int)(y / RowHeight);
        return slot == EarlyFinishAfterRound ? null : RowForSlot(slot);
    }

    private int RowForSlot(int slot) => slot > EarlyFinishAfterRound ? slot - 1 : slot;

    /// <summary>Строки раздач, которые пересекают полосу <paramref name="top"/>…<paramref name="bottom"/>.</summary>
    public (int First, int Last) RowsIn(float top, float bottom)
    {
        if (RowCount == 0 || bottom <= top || bottom <= 0 || top >= BodyHeight)
        {
            return (0, -1);
        }

        var first = Math.Max(0, RowForSlot((int)(top / RowHeight)));
        var lastSlot = (int)MathF.Ceiling(bottom / RowHeight) - 1;
        var last = Math.Min(lastSlot == EarlyFinishAfterRound ? lastSlot - 1 : RowForSlot(lastSlot), RowCount - 1);
        return (first, last);
    }

    private float[] Scaled(ReadOnlySpan<float> baseSizes)
    {
        var sizes = baseSizes.ToArray();
        for (var index = 0; index < sizes.Length; index++) sizes[index] *= Scale;
        return sizes;
    }

    private static float[] Offsets(float[] sizes)
    {
        var offsets = new float[sizes.Length];
        for (var i = 1; i < sizes.Length; i++)
        {
            offsets[i] = offsets[i - 1] + sizes[i - 1];
        }

        return offsets;
    }
}
