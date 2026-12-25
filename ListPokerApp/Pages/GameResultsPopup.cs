using CommunityToolkit.Maui.Views;
using ListPoker.Core.Table;

namespace ListPokerApp.Pages;

internal enum ResultsAction { Close, Export, Games }

internal sealed class GameResultsPopup : Popup<ResultsAction>
{
    public GameResultsPopup(GameResults results)
    {
        var content = new VerticalStackLayout { WidthRequest = 420, Spacing = 12, Padding = 8 };
        content.Add(new Label { Text = "Итоги игры", FontSize = 24, FontAttributes = FontAttributes.Bold });
        if (results.Progress is not null)
            content.Add(new Label { Text = results.Progress });
        content.Add(new Label
        {
            Text = results.Winners, TextColor = Color.FromArgb("#196A32"),
            FontSize = 18, FontAttributes = FontAttributes.Bold,
        });

        var standings = new VerticalStackLayout { Spacing = 2 };
        standings.Add(Row("Место", "Игрок", "Счёт", header: true));
        foreach (var player in results.Players)
            standings.Add(Row(player.Place.ToString(), player.Name, player.Score, winner: player.Place == 1));
        content.Add(new ScrollView { Content = standings, MaximumHeightRequest = 260 });

        var close = new Button { Text = "Закрыть" };
        var games = new Button { Text = "К списку игр" };
        var export = new Button { Text = "Экспорт" };
        close.Clicked += async (_, _) => await CloseAsync(ResultsAction.Close);
        export.Clicked += async (_, _) => await CloseAsync(ResultsAction.Export);
        games.Clicked += async (_, _) => await CloseAsync(ResultsAction.Games);
        content.Add(new HorizontalStackLayout
        {
            Spacing = 8, HorizontalOptions = LayoutOptions.End,
            Children = { close, export, games },
        });
        Content = content;
    }

    private static Grid Row(string place, string name, string score, bool header = false, bool winner = false)
    {
        var row = new Grid
        {
            Padding = new Thickness(10, 6),
            BackgroundColor = winner ? Color.FromArgb("#D9F0DE") : Colors.Transparent,
            ColumnDefinitions = { new(64), new(GridLength.Star), new(72) },
        };
        var font = header || winner ? FontAttributes.Bold : FontAttributes.None;
        row.Add(new Label { Text = place, FontAttributes = font }, 0);
        row.Add(new Label { Text = name, FontAttributes = font }, 1);
        row.Add(new Label { Text = score, FontAttributes = font, HorizontalTextAlignment = TextAlignment.End }, 2);
        return row;
    }
}
