namespace ListPokerApp.Controls.ScoreTable;

/// <summary>Отрисовка одной части таблицы для её <see cref="GraphicsView"/>.</summary>
internal sealed class TableDrawable(ScoreTableView owner, TablePart part) : IDrawable
{
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (owner.State is { } state && owner.CurrentLayout is { } layout)
        {
            TableRenderer.Draw(canvas, state, layout, part, dirtyRect,
                pinDealer: owner.Width < layout.TotalSize.Width, scoreHighlightOpacity: owner.ScoreHighlightOpacity);
        }
    }
}
