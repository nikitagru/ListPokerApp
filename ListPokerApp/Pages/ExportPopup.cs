using CommunityToolkit.Maui.Views;
using ListPokerApp.Services;

namespace ListPokerApp.Pages;

internal sealed class ExportPopup : Popup<ExportFormat>
{
    public ExportPopup()
    {
        Content = new VerticalStackLayout
        {
            WidthRequest = 300, Spacing = 10, Padding = 8,
            Children =
            {
                new Label { Text = "Экспорт игры", FontSize = 24, FontAttributes = FontAttributes.Bold },
                Choice("CSV — данные для Excel", ExportFormat.Csv),
                Choice("PNG — изображение таблицы", ExportFormat.Png),
                Choice("Отмена", ExportFormat.Cancel),
            },
        };
    }

    private Button Choice(string text, ExportFormat format)
    {
        var button = new Button { Text = text };
        button.Clicked += async (_, _) => await CloseAsync(format);
        return button;
    }
}
