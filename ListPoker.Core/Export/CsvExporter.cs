using System.Globalization;
using System.Text;
using ListPoker.Core.Calculation;
using ListPoker.Core.Model;

namespace ListPoker.Core.Export;

/// <summary>Записывает таблицу с итогами в UTF-8 с BOM. Поток остаётся открытым.</summary>
public static class CsvExporter
{
    private static readonly string[] Columns = ["З", "В", "Тёмная", "Оч", "Счёт"];

    public static void Write(Game game, GameSummary summary, Stream output)
    {
        using var writer = new StreamWriter(output, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
            leaveOpen: true) { NewLine = "\r\n" };

        List<string> fields = ["№", "K", "Сдаёт"];
        foreach (var player in game.Players)
        {
            foreach (var column in Columns)
            {
                fields.Add(Text($"{player.Name} {column}"));
            }
        }
        writer.WriteLine(string.Join(';', fields));

        for (var index = 0; index < game.Rounds.Length; index++)
        {
            var round = game.Rounds[index];
            var result = summary.Rounds[index];
            fields.Clear();
            fields.Add(Number(round.Number));
            fields.Add(Number(round.Cards));
            fields.Add(Text(game.Players[round.DealerIndex].Name));
            for (var seat = 0; seat < round.Entries.Length; seat++)
            {
                var entry = round.Entries[seat];
                fields.Add(Number(entry.Bid));
                fields.Add(Number(entry.Tricks));
                fields.Add(entry.Dark ? "1" : "0");
                fields.Add(Number(result.Scores[seat]));
                fields.Add(Number(result.Cumulative[seat]));
            }
            writer.WriteLine(string.Join(';', fields));
        }

        // Оба итога выровнены по последнему столбцу каждого блока («Счёт»).
        var totals = new string?[fields.Count];
        var places = new string?[fields.Count];
        totals[0] = "Счёт";
        places[0] = "Место";
        for (var seat = 0; seat < game.Players.Length; seat++)
        {
            var column = 2 + (seat + 1) * Columns.Length;
            totals[column] = Number(summary.TotalScores[seat]);
            places[column] = Number(summary.Places?[seat]);
        }
        writer.WriteLine(string.Join(';', totals));
        writer.WriteLine(string.Join(';', places));
    }

    private static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    private static string Text(string value)
    {
        // Кавычки CSV не мешают Excel интерпретировать имя как формулу.
        var trimmed = value.AsSpan().TrimStart();
        if (!trimmed.IsEmpty && trimmed[0] is '=' or '+' or '-' or '@')
            value = "'" + value;

        return value.IndexOfAny([';', '"', '\r', '\n']) < 0
            ? value
            : "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
