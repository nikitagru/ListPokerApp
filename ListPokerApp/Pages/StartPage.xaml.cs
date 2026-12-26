using ListPokerApp.ViewModels;

namespace ListPokerApp.Pages;

public partial class StartPage : ContentPage
{
    private readonly StartViewModel viewModel;

    public StartPage(StartViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = this.viewModel = viewModel;
        InitializeGameListInput();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        viewModel.StartObservingGames();
        if (viewModel is { IsReady: false, CanRetry: false } &&
            viewModel.LoadCommand.CanExecute(null))
        {
            viewModel.LoadCommand.Execute(null);
        }
    }

    protected override void OnDisappearing()
    {
        viewModel.StopObservingGames();
        base.OnDisappearing();
    }

    partial void InitializeGameListInput();
}
