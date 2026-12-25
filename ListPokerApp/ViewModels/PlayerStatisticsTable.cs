using System.Collections.Immutable;
using System.Globalization;
using ListPoker.Core.Model;
using ListPoker.Core.Services;
using ListPoker.Core.Statistics;

namespace ListPokerApp.ViewModels;

public sealed record PlayerCountOption(int? Count, bool Available, bool Selected)
{
    public string Title => Count?.ToString() ?? "Все";

    public static ImmutableArray<PlayerCountOption> Build(IEnumerable<GameLibraryEntry> games, int? saved)
    {
        var available = StatisticsCalculator.AvailablePlayerCounts(games);
        var all = saved is null || !available.Contains(saved.Value);
        return [new(null, true, all),
            .. Enumerable.Range(Game.MinPlayers, Game.MaxPlayers - Game.MinPlayers + 1)
                .Select(n => new PlayerCountOption(n, available.Contains(n), !all && n == saved))];
    }
}

public sealed record StatColumn(string Title, int Width, Func<PlayerStats, IComparable?> Value,
    string Format = "0", bool RequiresSize = false, bool Ascending = false)
{
    public string FormatValue(PlayerStats stats)
    {
        if (stats.Games == 0) return "—";
        return Value(stats) switch
        {
            IFormattable number => number.ToString(Format, CultureInfo.GetCultureInfo("ru-RU")).Replace('-', '−'),
            _ => "—",
        };
    }
}

public sealed record StatHeader(StatColumn Column, string Title, bool Selected);
public sealed record StatCell(int Width, string Text);
public sealed record PlayerRow(Player Player, ImmutableArray<StatCell> Cells);

/// <summary>Заголовки и строки используют одни и те же столбцы. Сортируем до округления.</summary>
internal sealed class PlayerStatisticsTable
{
    private static readonly StatColumn Name = new("Игрок", 140, s => s.Player.Name, Ascending: true);
    private static readonly StatColumn Wins = new("Побед", 70, s => s.Wins);
    private static readonly StatColumn[] Columns =
    [
        Name,
        new("Игр", 52, s => s.Games),
        Wins,
        new("% побед", 86, s => s.WinRate, "0.#%"),
        new("Точность", 96, s => s.BidAccuracy, "0.#%"),
        new("В тёмную", 94, s => s.VoluntaryDarkBids),
        new("Ср. место", 96, s => s.AveragePlace, "0.##", RequiresSize: true, Ascending: true),
        new("Ср. счёт", 90, s => s.AverageScore, "0.##", RequiresSize: true),
        new("Лучший", 88, s => s.BestScore, RequiresSize: true),
        new("Худший", 88, s => s.WorstScore, RequiresSize: true),
    ];

    private StatColumn sort = Wins;
    private bool ascending;

    public void SortBy(StatColumn column)
    {
        ascending = column == sort ? !ascending : column.Ascending;
        sort = column;
    }

    public ImmutableArray<StatHeader> Headers(bool singleSize)
    {
        if (!singleSize && sort.RequiresSize) SortBy(Wins);
        var arrow = ascending ? " ↑" : " ↓";
        return [.. Columns.Where(c => singleSize || !c.RequiresSize)
            .Select(c => new StatHeader(c, c.Title + (c == sort ? arrow : ""), c == sort))];
    }

    public ImmutableArray<PlayerRow> Rows(IEnumerable<PlayerStats> stats, ImmutableArray<StatHeader> headers)
    {
        var groups = stats.OrderBy(s => s.Games == 0);
        var ordered = ascending ? groups.ThenBy(sort.Value) : groups.ThenByDescending(sort.Value);
        return [.. ordered.ThenBy(s => s.Player.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => new PlayerRow(s.Player, [.. headers
                .Select(h => new StatCell(h.Column.Width, h.Column.FormatValue(s)))]))];
    }
}
