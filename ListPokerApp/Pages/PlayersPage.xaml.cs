using ListPokerApp.ViewModels;

namespace ListPokerApp.Pages;

public partial class PlayersPage : ContentPage
{
    private readonly PlayersViewModel viewModel;

    public PlayersPage(PlayersViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        viewModel.Activate();
    }

    protected override void OnDisappearing()
    {
        viewModel.Deactivate();
        base.OnDisappearing();
    }

    private async void OnPlayerMenu(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: PlayerRow row }) return;
        var action = await DisplayActionSheetAsync(row.Player.Name, "Отмена", "Удалить", "Переименовать");
        if (action == "Переименовать")
        {
            viewModel.RenameCommand.Execute(row.Player);
            PlayerName.Focus();
            PlayerName.CursorPosition = 0;
            PlayerName.SelectionLength = row.Player.Name.Length;
        }
        else if (action == "Удалить")
        {
            await viewModel.DeleteCommand.ExecuteAsync(row.Player);
        }
    }
}
