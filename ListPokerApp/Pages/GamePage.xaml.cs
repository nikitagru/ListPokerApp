using ListPoker.Core.Model;
using ListPoker.Core.Session;
using ListPokerApp.Services;
using ListPokerApp.ViewModels;

namespace ListPokerApp.Pages;

public partial class GamePage : ContentPage
{
    private readonly GameViewModel viewModel;
    private readonly IPlatformInput input;
    private int wheel;
    private bool visible;

    public GamePage(GameViewModel viewModel, IPlatformInput input)
    {
        this.viewModel = viewModel;
        this.input = input;
        InitializeComponent();
        BindingContext = viewModel;
        Table.CellTapped += (_, hit) =>
        {
            if (hit.InputCell is { } cell) viewModel.Select(cell);
        };
        Table.DarkToggleTapped += (_, cell) => viewModel.Select(cell, toggleDark: true);
        Table.CellDoubleTapped += (_, hit) =>
            viewModel.BeginEdit(hit.InputCell ?? new CellRef(hit.Row, hit.Player, CellKind.Bid));
        Table.EditApplyTapped += (_, _) => viewModel.ApplyEdit();
        Table.EditCancelTapped += (_, _) => viewModel.HandleKeyCommand.Execute(new KeyInput(InputKey.Escape));
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        visible = true;
        viewModel.Activate();
        input.KeyPressed += OnKeyPressed;
        input.ZoomWheel += OnZoomWheel;
        input.IsCapturing = true;
    }

    protected override void OnDisappearing()
    {
        visible = false;
        input.IsCapturing = false;
        input.KeyPressed -= OnKeyPressed;
        input.ZoomWheel -= OnZoomWheel;
        wheel = 0;
        viewModel.Deactivate();
        base.OnDisappearing();
    }

    private void OnKeyPressed(object? sender, KeyInput key) => viewModel.HandleKeyCommand.Execute(key);

    private void OnZoomWheel(object? sender, int delta)
    {
        wheel += delta;
        var steps = wheel / 120;
        wheel %= 120;
        if (steps != 0) viewModel.Zoom(steps);
    }

    private async void OnMenuClicked(object? sender, EventArgs e)
    {
        input.IsCapturing = false;
        try
        {
            var choice = await DisplayActionSheetAsync("Игра", "Отмена", null, "Игроки");
            if (choice == "Игроки") await viewModel.PlayersCommand.ExecuteAsync(null);
        }
        finally
        {
            if (visible) input.IsCapturing = true;
        }
    }
}
