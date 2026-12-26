using System.Globalization;
using ListPoker.Core.Rules;
using ListPoker.Core.Table;
using static ListPokerApp.Controls.ScoreTable.TableTheme;
using Font = Microsoft.Maui.Graphics.Font;

namespace ListPokerApp.Controls.ScoreTable;

/// <summary>Рисует снимок партии в координатах одной закреплённой или прокручиваемой части.</summary>
public static class TableRenderer
{
    private const string DealerMark = " · сдаёт";

    public static void Draw(ICanvas canvas, TableState table, TableLayout layout, TablePart part, RectF dirtyRect,
        bool pinDealer = false, float scoreHighlightOpacity = 0)
    {
        canvas.SaveState();
        canvas.ClipRectangle(dirtyRect);
        canvas.Antialias = true;
        switch (part)
        {
            case TablePart.TopLeft:
                DrawTopLeft(canvas, layout, pinDealer ? table.Headers.FirstOrDefault(h => h.IsDealer)?.Name : null);
                break;
            case TablePart.Header:
                DrawHeader(canvas, table, layout);
                break;
            case TablePart.Side:
                DrawSide(canvas, table, layout, dirtyRect);
                break;
            case TablePart.Body:
                DrawBody(canvas, table, layout, dirtyRect, scoreHighlightOpacity);
                break;
            case TablePart.BottomLeft:
                DrawBottomLeft(canvas, layout);
                break;
            case TablePart.Footer:
                DrawFooter(canvas, table, layout);
                break;
        }
        canvas.RestoreState();
    }

    private static void DrawTopLeft(ICanvas canvas, TableLayout layout, string? dealer)
    {
        var size = layout.PartSize(TablePart.TopLeft);
        Fill(canvas, HeaderBack, new RectF(0, 0, size.Width, size.Height));

        SetFont(canvas, BoldFont, layout.FontSize, Text);
        DrawText(canvas, "№", layout.CornerCell(ServiceColumn.Number), 0);
        DrawText(canvas, "K", layout.CornerCell(ServiceColumn.Cards), 0);
        var title = layout.CornerCell(ServiceColumn.Dealer);
        if (dealer is not null)
        {
            var name = new RectF(title.X, 0, title.Width, layout.HeaderNameHeight);
            Fill(canvas, DealerHeaderBack, name);
            var limit = (int)((name.Width - 2 * layout.CellPadding) / layout.FontSize);
            DrawText(canvas, Truncate(dealer, limit), name, layout.CellPadding, HorizontalAlignment.Left);
            title = new RectF(title.X, name.Bottom, title.Width, layout.HeaderColumnsHeight);
        }
        DrawText(canvas, "Сдаёт", title, layout.CellPadding, HorizontalAlignment.Left);

        VerticalLine(canvas, GridLine, 1, layout.ServiceColumnX(ServiceColumn.Cards), 0, size.Height);
        VerticalLine(canvas, GridLine, 1, layout.ServiceColumnX(ServiceColumn.Dealer), 0, size.Height);
        HorizontalLine(canvas, BlockLine, 2, 0, size.Width, size.Height - 1);
        VerticalLine(canvas, BlockLine, 2, size.Width - 1, 0, size.Height);
    }

    private static void DrawHeader(ICanvas canvas, TableState table, TableLayout layout)
    {
        var size = layout.PartSize(TablePart.Header);
        Fill(canvas, HeaderBack, new RectF(0, 0, size.Width, size.Height));

        for (var player = 0; player < table.Headers.Length; player++)
        {
            var name = layout.HeaderName(player);
            var header = table.Headers[player];
            if (header.IsDealer)
            {
                Fill(canvas, DealerHeaderBack, new RectF(name.X, 0, name.Width, size.Height));
            }
            else if (header.IsWinner)
            {
                Fill(canvas, LeaderBack, new RectF(name.X, 0, name.Width, size.Height));
            }

            // Резервируем место для «сдаёт» и для широких заглавных букв в имени.
            var suffix = header.IsDealer ? DealerMark : string.Empty;
            var nameWidth = name.Width - 2 * layout.CellPadding - suffix.Length * layout.FontSize * 0.6f;
            var title = Truncate(header.Name, Math.Max(1, (int)(nameWidth / layout.FontSize))) + suffix;
            SetFont(canvas, BoldFont, layout.FontSize, Text);
            DrawText(canvas, title, name, layout.CellPadding);

            SetFont(canvas, RegularFont, layout.FontSize * 0.9f, MutedText);
            DrawText(canvas, "З", layout.HeaderColumn(player, PlayerColumn.Bid), 0);
            DrawText(canvas, "В", layout.HeaderColumn(player, PlayerColumn.Tricks), 0);
            DrawText(canvas, "Оч", layout.HeaderColumn(player, PlayerColumn.Points), 0);
            DrawText(canvas, "Счёт", layout.HeaderColumn(player, PlayerColumn.Score), 0);

            foreach (var column in (ReadOnlySpan<PlayerColumn>)[PlayerColumn.Tricks, PlayerColumn.Points, PlayerColumn.Score])
            {
                VerticalLine(canvas, GridLine, 1, layout.PlayerColumnX(player, column), layout.HeaderNameHeight, size.Height);
            }

            if (player > 0)
            {
                VerticalLine(canvas, BlockLine, 1, layout.BlockX(player), 0, size.Height);
            }
        }

        HorizontalLine(canvas, GridLine, 1, 0, size.Width, layout.HeaderNameHeight);
        HorizontalLine(canvas, BlockLine, 2, 0, size.Width, size.Height - 1);
    }

    private static void DrawSide(ICanvas canvas, TableState table, TableLayout layout, RectF dirtyRect)
    {
        var (first, last) = layout.RowsIn(dirtyRect.Top, dirtyRect.Bottom);
        for (var index = first; index <= last; index++)
        {
            var row = table.Rows[index];
            var y = layout.RowY(index);
            Fill(canvas, RowBack(row), new RectF(0, y, layout.SideWidth, layout.RowHeight));
            var color = row.Kind == TableRowKind.Future ? MutedText : Text;
            SetFont(canvas, row.ShowActiveMarker || row.ShowEditIcon ? BoldFont : RegularFont, layout.FontSize, color);
            var number = layout.SideCell(index, ServiceColumn.Number);
            if (row.ShowActiveMarker || row.ShowEditIcon)
            {
                var width = row.ShowActiveMarker ? DrawActiveMarker(canvas, layout, number) : DrawPencil(canvas, layout, number);
                number = number with { X = number.X + width, Width = number.Width - width };
            }
            DrawText(canvas, ScoreFormat.Number(row.Number), number, 0);

            var cards = layout.SideCell(index, ServiceColumn.Cards);
            if (row.IsFinalPlateau)
            {
                var width = layout.SmallFontSize;
                DrawDarkMark(canvas, layout, new RectF(cards.Right - width, y, width, cards.Height), true, color);
                cards.Width -= width;
            }
            DrawText(canvas, ScoreFormat.Number(row.Cards), cards, 0);

            var dealer = layout.SideCell(index, ServiceColumn.Dealer);
            if (row.ShowEditButtons)
            {
                dealer.Width = layout.EditButtonRect(index, EditButton.Apply).Left - dealer.Left;
                DrawEditButton(canvas, layout, index, EditButton.Apply);
                DrawEditButton(canvas, layout, index, EditButton.Cancel);
            }
            var name = Truncate(row.DealerName, MaxChars(dealer.Width - 2 * layout.CellPadding, layout.FontSize));
            DrawText(canvas, name, dealer, layout.CellPadding, HorizontalAlignment.Left);

            DrawRowLines(canvas, row, layout, index, layout.SideWidth);
        }

        VerticalLine(canvas, GridLine, 1, layout.ServiceColumnX(ServiceColumn.Cards), dirtyRect.Top, dirtyRect.Bottom);
        VerticalLine(canvas, GridLine, 1, layout.ServiceColumnX(ServiceColumn.Dealer), dirtyRect.Top, dirtyRect.Bottom);
        VerticalLine(canvas, BlockLine, 2, layout.SideWidth - 1, dirtyRect.Top, dirtyRect.Bottom);
        DrawEarlyFinish(canvas, layout, TablePart.Side, dirtyRect);
    }

    private static void DrawBody(ICanvas canvas, TableState table, TableLayout layout, RectF dirtyRect,
        float scoreHighlightOpacity)
    {
        var highlight = scoreHighlightOpacity > 0 ? ChangedScoreBack.WithAlpha(scoreHighlightOpacity) : null;
        var (first, last) = layout.RowsIn(dirtyRect.Top, dirtyRect.Bottom);
        for (var index = first; index <= last; index++)
        {
            var row = table.Rows[index];
            var rect = layout.RowRect(index);
            Fill(canvas, RowBack(row), rect);
            for (var player = 0; player < row.Players.Length; player++)
            {
                var cells = row.Players[player];
                if (cells.Bid.IsDealerBlock)
                {
                    Fill(canvas, DealerTint, new RectF(layout.BlockX(player), rect.Y, layout.BlockWidth, rect.Height));
                }

                var bid = layout.CellRect(index, player, PlayerColumn.Bid);
                var valueArea = bid;
                if (cells.Bid.IsDark || cells.Bid.CanToggleDark)
                {
                    var mark = layout.DarkMarkRect(index, player);
                    DrawDarkMark(canvas, layout, mark, cells.Bid.IsDark, cells.Bid.IsDark ? Text : MutedText);
                    valueArea.Width -= mark.Width;
                }
                DrawInput(canvas, layout, cells.Bid, bid, valueArea);
                var tricks = layout.CellRect(index, player, PlayerColumn.Tricks);
                DrawInput(canvas, layout, cells.Tricks, tricks, tricks);

                var pointsColor = cells.Points.Outcome switch
                {
                    BidOutcome.Exact => Positive,
                    BidOutcome.Under => Negative,
                    _ => Text,
                };
                SetFont(canvas, RegularFont, layout.FontSize, pointsColor);
                DrawText(canvas, cells.Points.Text, layout.CellRect(index, player, PlayerColumn.Points),
                    layout.CellPadding, HorizontalAlignment.Right);
                var score = layout.CellRect(index, player, PlayerColumn.Score);
                if (cells.Score.ScoreChanged && highlight is not null) Fill(canvas, highlight, score);
                canvas.FontColor = cells.Score.IsNegative ? Negative : Text;
                DrawText(canvas, cells.Score.Text, score, layout.CellPadding, HorizontalAlignment.Right);
            }

            DrawRowLines(canvas, row, layout, index, layout.BodyWidth);
        }

        for (var player = 0; player < table.Headers.Length; player++)
        {
            foreach (var column in (ReadOnlySpan<PlayerColumn>)[PlayerColumn.Tricks, PlayerColumn.Points, PlayerColumn.Score])
            {
                VerticalLine(canvas, GridLine, 1, layout.PlayerColumnX(player, column), dirtyRect.Top, dirtyRect.Bottom);
            }
            if (player > 0) VerticalLine(canvas, BlockLine, 1, layout.BlockX(player), dirtyRect.Top, dirtyRect.Bottom);
        }
        DrawEarlyFinish(canvas, layout, TablePart.Body, dirtyRect);
    }

    private static void DrawInput(ICanvas canvas, TableLayout layout, TableCell cell, RectF rect, RectF valueArea)
    {
        if (cell.QueueNumber is { } queue)
        {
            var corner = valueArea with { Height = layout.SmallFontSize * 1.2f };
            SetFont(canvas, RegularFont, layout.SmallFontSize * 0.85f, MutedText);
            DrawText(canvas, ScoreFormat.Number(queue), corner, layout.CellPadding, HorizontalAlignment.Right);
        }
        if (cell.ForbiddenBid is { } forbidden)
        {
            DrawForbiddenBid(canvas, layout, valueArea, forbidden);
        }
        else
        {
            var suggested = cell.SuggestedValue.HasValue;
            SetFont(canvas, suggested ? SuggestedFont : RegularFont, layout.FontSize, suggested ? MutedText : Text);
            DrawText(canvas, cell.Text, valueArea, 0);
            if (cell.EntryBuffer.HasValue)
            {
                var x = valueArea.Center.X + (cell.Text.Length * 0.28f + 0.12f) * layout.FontSize;
                VerticalLine(canvas, Text, layout.Scale, x, rect.Center.Y - layout.FontSize / 2,
                    rect.Center.Y + layout.FontSize / 2);
            }
        }

        if (cell.HasError) DrawFrame(canvas, rect, Error, layout.Scale, 1.5f);
        if (cell.IsFocused) DrawFrame(canvas, rect, Focus, layout.Scale, cell.HasError ? 4 : 1.5f);
    }

    private static void DrawFrame(ICanvas canvas, RectF rect, Color color, float scale, float inset)
    {
        inset *= scale;
        canvas.StrokeColor = color;
        canvas.StrokeSize = 1.5f * scale;
        canvas.DrawRectangle(rect.X + inset, rect.Y + inset, rect.Width - 2 * inset, rect.Height - 2 * inset);
    }

    private static void DrawEarlyFinish(ICanvas canvas, TableLayout layout, TablePart part, RectF dirtyRect)
    {
        if (layout.EarlyFinishAfterRound is not { } after) return;
        var width = part == TablePart.Side ? layout.SideWidth : layout.BodyWidth;
        var band = new RectF(0, after * layout.RowHeight, width, layout.RowHeight);
        if (!band.IntersectsWith(dirtyRect)) return;

        Fill(canvas, HeaderBack, band);
        if (part == TablePart.Side)
        {
            SetFont(canvas, BoldFont, layout.FontSize * 0.85f, Text);
            DrawText(canvas, "Игра завершена досрочно", band, layout.CellPadding);
        }
        else
        {
            HorizontalLine(canvas, StageLine, 2 * layout.Scale, 0, width, band.Center.Y);
        }
    }

    private static void DrawBottomLeft(ICanvas canvas, TableLayout layout)
    {
        var size = layout.PartSize(TablePart.BottomLeft);
        Fill(canvas, HeaderBack, new RectF(0, 0, size.Width, size.Height));

        SetFont(canvas, BoldFont, layout.FontSize, Text);
        DrawText(canvas, "Счёт", layout.FooterLabel(0), layout.CellPadding, HorizontalAlignment.Left);
        DrawText(canvas, "Место", layout.FooterLabel(1), layout.CellPadding, HorizontalAlignment.Left);

        HorizontalLine(canvas, GridLine, 1, 0, size.Width, layout.FooterRowHeight);
        HorizontalLine(canvas, BlockLine, 2, 0, size.Width, 1);
        VerticalLine(canvas, BlockLine, 2, size.Width - 1, 0, size.Height);
    }

    private static void DrawFooter(ICanvas canvas, TableState table, TableLayout layout)
    {
        var size = layout.PartSize(TablePart.Footer);
        Fill(canvas, HeaderBack, new RectF(0, 0, size.Width, size.Height));

        for (var player = 0; player < table.Headers.Length; player++)
        {
            if (table.Headers[player].IsLeader)
            {
                Fill(canvas, LeaderBack, new RectF(layout.BlockX(player), 0, layout.BlockWidth, size.Height));
            }

            var total = table.Totals[player];
            SetFont(canvas, BoldFont, layout.FontSize, total.IsNegative ? Negative : Text);
            DrawText(canvas, total.Score, layout.FooterCell(0, player), layout.CellPadding);

            SetFont(canvas, table.Headers[player].IsWinner ? BoldFont : RegularFont, layout.FontSize, Text);
            DrawText(canvas, total.Place, layout.FooterCell(1, player), layout.CellPadding);

            if (player > 0)
            {
                VerticalLine(canvas, BlockLine, 1, layout.BlockX(player), 0, size.Height);
            }
        }

        HorizontalLine(canvas, GridLine, 1, 0, size.Width, layout.FooterRowHeight);
        HorizontalLine(canvas, BlockLine, 2, 0, size.Width, 1);
    }

    /// <summary>● — «в тёмную»: круг в центре зоны значка.</summary>
    private static void DrawDarkMark(ICanvas canvas, TableLayout layout, RectF zone, bool filled, Color color)
    {
        var radius = layout.SmallFontSize * 0.3f;
        if (filled)
        {
            canvas.FillColor = color;
            canvas.FillCircle(zone.Center.X, zone.Center.Y, radius);
        }
        else
        {
            canvas.StrokeColor = color;
            canvas.StrokeSize = layout.Scale;
            canvas.DrawCircle(zone.Center.X, zone.Center.Y, radius);
        }
    }

    /// <summary>▶ — активная строка: треугольник у левого края ячейки №. Возвращает занятую ширину.</summary>
    private static float DrawActiveMarker(ICanvas canvas, TableLayout layout, RectF cell)
    {
        var height = layout.FontSize * 0.6f;
        var width = height * 0.8f;
        var left = cell.X + layout.CellPadding * 0.75f;
        var middle = cell.Center.Y;

        var triangle = new PathF();
        triangle.MoveTo(left, middle - height / 2);
        triangle.LineTo(left + width, middle);
        triangle.LineTo(left, middle + height / 2);
        triangle.Close();
        canvas.FillColor = Text;
        canvas.FillPath(triangle);
        return left + width - cell.X;
    }

    /// <summary>
    /// ✕n — запрещённый заказ раздающего: крест и число, вместе по центру области.
    /// Текст не измеряется: ширина цифры оценивается как 0,56 кегля (цифры в Segoe UI одной ширины).
    /// </summary>
    private static void DrawForbiddenBid(ICanvas canvas, TableLayout layout, RectF area, int forbidden)
    {
        var text = forbidden.ToString(CultureInfo.InvariantCulture);
        var cross = layout.FontSize * 0.5f;
        var gap = layout.FontSize * 0.15f;
        var groupWidth = cross + gap + text.Length * layout.FontSize * 0.56f;
        var left = area.Center.X - groupWidth / 2;
        var top = area.Center.Y - cross / 2;

        canvas.StrokeColor = Negative;
        canvas.StrokeSize = Math.Max(1, 1.5f * layout.Scale);
        canvas.StrokeLineCap = LineCap.Round;
        canvas.DrawLine(left, top, left + cross, top + cross);
        canvas.DrawLine(left, top + cross, left + cross, top);
        canvas.StrokeLineCap = LineCap.Butt;

        SetFont(canvas, RegularFont, layout.FontSize, Negative);
        var textLeft = left + cross + gap;
        canvas.DrawString(text, textLeft, area.Y, area.Right - textLeft, area.Height, HorizontalAlignment.Left, VerticalAlignment.Center);
    }

    private static float DrawPencil(ICanvas canvas, TableLayout layout, RectF cell)
    {
        var x = cell.Left + 2 * layout.Scale;
        var y = cell.Center.Y;
        var size = 8 * layout.Scale;
        var shape = new PathF();
        shape.MoveTo(x, y + size / 2);
        shape.LineTo(x + size * 0.15f, y);
        shape.LineTo(x + size * 0.8f, y - size * 0.65f);
        shape.LineTo(x + size * 1.15f, y - size * 0.3f);
        shape.LineTo(x + size / 2, y + size * 0.35f);
        shape.Close();
        canvas.FillColor = Focus;
        canvas.FillPath(shape);
        return x + size * 1.15f - cell.X;
    }

    private static void DrawEditButton(ICanvas canvas, TableLayout layout, int row, EditButton button)
    {
        var rect = layout.EditButtonRect(row, button);
        var x = rect.Center.X;
        var y = rect.Center.Y;
        var r = 5 * layout.Scale;
        canvas.StrokeColor = button == EditButton.Apply ? Positive : Negative;
        canvas.StrokeSize = 2 * layout.Scale;
        if (button == EditButton.Apply)
        {
            canvas.DrawLine(x - r, y, x - r * 0.3f, y + r * 0.7f);
            canvas.DrawLine(x - r * 0.3f, y + r * 0.7f, x + r, y - r);
        }
        else
        {
            canvas.DrawLine(x - r, y - r, x + r, y + r);
            canvas.DrawLine(x - r, y + r, x + r, y - r);
        }
    }

    private static void DrawRowLines(ICanvas canvas, TableRow row, TableLayout layout, int index, float right)
    {
        var y = layout.RowY(index);
        HorizontalLine(canvas, GridLine, 1, 0, right, y + layout.RowHeight);
        if (row.HasStageBoundary) HorizontalLine(canvas, StageLine, 2.5f * layout.Scale, 0, right, y);
    }

    private static void SetFont(ICanvas canvas, Font font, float size, Color color)
    {
        canvas.Font = font;
        canvas.FontSize = size;
        canvas.FontColor = color;
    }

    private static void DrawText(ICanvas canvas, string text, RectF rect, float padding, HorizontalAlignment alignment = HorizontalAlignment.Center) =>
        canvas.DrawString(text, rect.X + padding, rect.Y, rect.Width - 2 * padding, rect.Height, alignment, VerticalAlignment.Center);

    private static void Fill(ICanvas canvas, Color color, RectF rect)
    {
        canvas.FillColor = color;
        canvas.FillRectangle(rect);
    }

    private static void HorizontalLine(ICanvas canvas, Color color, float width, float left, float right, float y)
    {
        canvas.StrokeColor = color;
        canvas.StrokeSize = width;
        canvas.DrawLine(left, y, right, y);
    }

    private static void VerticalLine(ICanvas canvas, Color color, float width, float x, float top, float bottom)
    {
        canvas.StrokeColor = color;
        canvas.StrokeSize = width;
        canvas.DrawLine(x, top, x, bottom);
    }

    // Текст не измеряется: число символов оценивается по средней ширине знака.
    private static int MaxChars(float width, float fontSize) => Math.Max(1, (int)(width / (fontSize * 0.6f)));

    private static string Truncate(string text, int maxChars)
    {
        if (text.Length <= maxChars) return text;
        var starts = StringInfo.ParseCombiningCharacters(text);
        return starts.Length <= maxChars ? text : text[..starts[Math.Max(0, maxChars - 1)]] + "…";
    }
}
