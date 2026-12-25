using Microsoft.Maui.Graphics.Skia;
using ListPoker.Core.Table;

namespace ListPokerApp.Controls.ScoreTable;

/// <summary>
/// Вся таблица одной картинкой PNG через Skia: части рисуются без сдвигов при масштабе 100%
/// тем же рендером, что и на экране.
/// </summary>
public static class PngExporter
{
    public static void Write(TableState table, Stream stream)
    {
        const float pixelScale = 2; // Два пикселя на DIP для чёткого текста при печати.

        var layout = new TableLayout(table.Headers.Length, table.Rows.Length, 100, table.EarlyFinishAfterRound);
        var size = layout.TotalSize;
        var width = (int)MathF.Ceiling(size.Width * pixelScale);
        var height = (int)MathF.Ceiling(size.Height * pixelScale);

        using var context = new SkiaBitmapExportContext(width, height, 1);
        var canvas = context.Canvas;
        canvas.Scale(pixelScale, pixelScale);
        canvas.FillColor = Colors.White;
        canvas.FillRectangle(0, 0, size.Width, size.Height);

        foreach (var part in Enum.GetValues<TablePart>())
        {
            var origin = layout.PartOrigin(part);
            var partSize = layout.PartSize(part);
            var area = new RectF(0, 0, partSize.Width, partSize.Height);

            canvas.SaveState();
            canvas.Translate(origin.X, origin.Y);
            canvas.ClipRectangle(area);
            TableRenderer.Draw(canvas, table, layout, part, area);
            canvas.RestoreState();
        }

        context.WriteToStream(stream);
    }
}
