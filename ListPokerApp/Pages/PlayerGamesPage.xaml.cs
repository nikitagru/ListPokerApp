using ListPokerApp.ViewModels;

namespace ListPokerApp.Pages;

public partial class PlayerGamesPage : ContentPage
{
    private readonly PlayerGamesViewModel viewModel;

    public PlayerGamesPage(PlayerGamesViewModel viewModel)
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
}
