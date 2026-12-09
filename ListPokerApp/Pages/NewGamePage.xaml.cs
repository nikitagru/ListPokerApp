using ListPoker.Core.Model;
using ListPokerApp.ViewModels;

namespace ListPokerApp.Pages;

public partial class NewGamePage : ContentPage
{
    private readonly NewGameViewModel viewModel;

    public NewGamePage(NewGameViewModel viewModel)
    {
        this.viewModel = viewModel;
        InitializeComponent();
        BindingContext = viewModel;
    }

    private void OnNameLoaded(object? sender, EventArgs e)
    {
        if (sender is Entry { BindingContext: NewGameSeatViewModel { Number: 1 } } entry)
        {
            FocusInitialName(entry);
        }
    }

    private void OnNameHandlerChanged(object? sender, EventArgs e)
    {
        if (sender is Entry entry)
        {
            PrioritizeNameTabStop(entry);
        }
    }

    private void OnNameFocused(object? sender, FocusEventArgs e)
    {
        if (sender is Entry { BindingContext: NewGameSeatViewModel seat })
        {
            viewModel.ShowSuggestions(seat);
        }
    }

    private void OnNameCompleted(object? sender, EventArgs e)
    {
        if (sender is Entry { BindingContext: NewGameSeatViewModel seat } &&
            viewModel.IsLastSeat(seat) && viewModel.StartCommand.CanExecute(null))
        {
            viewModel.StartCommand.Execute(null);
        }
    }

    private void OnSuggestionSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is CollectionView { BindingContext: NewGameSeatViewModel seat } list &&
            e.CurrentSelection.FirstOrDefault() is Player player)
        {
            list.SelectedItem = null;
            viewModel.ChooseSuggestion(seat, player);
        }
    }

    private void OnDealerChecked(object? sender, CheckedChangedEventArgs e)
    {
        if (e.Value && sender is RadioButton { BindingContext: NewGameSeatViewModel seat })
        {
            viewModel.ChooseDealer(seat);
        }
    }

    partial void FocusInitialName(Entry entry);
    partial void PrioritizeNameTabStop(Entry entry);
}
