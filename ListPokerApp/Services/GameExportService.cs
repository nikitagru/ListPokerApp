using CommunityToolkit.Maui.Storage;
using ListPoker.Core.Calculation;
using ListPoker.Core.Export;
using ListPoker.Core.Model;
using ListPoker.Core.Table;
using ListPokerApp.Controls.ScoreTable;
using Microsoft.Extensions.Logging;

namespace ListPokerApp.Services;

public enum ExportFormat { Cancel, Csv, Png }

public sealed class GameExportService(IFileSaver saver, IDialogService dialogs, ILogger<GameExportService> logger)
{
    public async Task SaveAsync(Game game, GameSummary summary, ExportFormat format)
    {
        if (format == ExportFormat.Cancel) return;
        string path;
        try
        {
            using var stream = new MemoryStream();
            if (format == ExportFormat.Csv)
                CsvExporter.Write(game, summary, stream);
            else
                PngExporter.Write(TableStateBuilder.ForExport(game, summary), stream);

            stream.Position = 0;
            var name = ExportFileName.For(game) + (format == ExportFormat.Csv ? ".csv" : ".png");
            var result = await saver.SaveAsync(name, stream, CancellationToken.None);
            if (result.IsCancelled) return;
            if (!result.IsSuccessful) throw result.Exception ?? new IOException("Файл не сохранён.");
            path = result.FilePath ?? name;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка экспорта игры {GameId} в {Format}", game.Id, format);
            await dialogs.AlertAsync("Ошибка экспорта", "Не удалось сохранить файл. " + ex.Message);
            return;
        }

        await dialogs.AlertAsync("Экспорт завершён", $"Файл сохранён\n{path}");
    }
}
