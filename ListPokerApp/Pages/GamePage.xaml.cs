using ListPoker.Core.Model;
using ListPoker.Core.Session;
using CommunityToolkit.Maui.Extensions;
using ListPoker.Core.Table;
using ListPokerApp.Controls.ScoreTable;
using ListPokerApp.Services;
using ListPokerApp.ViewModels;

namespace ListPokerApp.Pages;

public partial class GamePage : ContentPage
{
    private readonly GameViewModel viewModel;
    private readonly IPlatformInput input;
    private int wheel;
    private bool visible;
    private bool showingDialog;

    public GamePage(GameViewModel viewModel, IPlatformInput input)
    {
        this.viewModel = viewModel;
        this.input = input;
        InitializeComponent();
        BindingContext = viewModel;
        viewModel.GameFinished += OnGameFinished;
        viewModel.ExportRequested += OnExportRequested;
        Table.PointerOverCell += OnPointerOverCell;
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

    private void OnPointerOverCell(object? sender, TableHit? hit)
    {
        if (hit is not { Column: PlayerColumn.Points } cell ||
            Table.State?.Rows[cell.Row].Players[cell.Player].Points is not
                { Kind: TableRowKind.Closed, Explanation: { } text } ||
            Table.CellBounds(cell) is not { } bounds)
        {
            PointsHint.IsVisible = false;
            return;
        }

        PointsHint.Text = text;
        PointsHint.IsVisible = true;
        var size = ((IView)PointsHint).Measure(Table.Width, Table.Height);
        var x = Math.Clamp(bounds.Center.X - size.Width / 2, 0, Math.Max(0, Table.Width - size.Width));
        var y = bounds.Top - size.Height - 4;
        if (y < 0) y = bounds.Bottom + 4;
        y = Math.Clamp(y, 0, Math.Max(0, Table.Height - size.Height));
        AbsoluteLayout.SetLayoutBounds(PointsHint, new Rect(x, y, size.Width, size.Height));
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        visible = true;
        viewModel.Activate();
        input.KeyPressed += OnKeyPressed;
        input.ZoomWheel += OnZoomWheel;
        input.IsCapturing = !showingDialog;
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
            string[] actions = viewModel.CanFinishEarly ? ["Завершить игру", "Игроки"]
                : viewModel.CanResume ? ["Продолжить игру", "Игроки"] : ["Игроки"];
            var choice = await DisplayActionSheetAsync("Игра", "Отмена", null, actions);
            if (choice == "Завершить игру") await viewModel.FinishEarlyCommand.ExecuteAsync(null);
            if (choice == "Продолжить игру") viewModel.ResumeCommand.Execute(null);
            if (choice == "Игроки") await viewModel.PlayersCommand.ExecuteAsync(null);
        }
        finally
        {
            if (visible && !showingDialog) input.IsCapturing = true;
        }
    }

    private async void OnGameFinished(object? sender, GameResults results) => await ShowDialogsAsync(results);

    private async void OnExportRequested(object? sender, EventArgs e) => await ShowDialogsAsync(null);

    private async Task ShowDialogsAsync(GameResults? results)
    {
        if (showingDialog) return;
        showingDialog = true;
        input.IsCapturing = false;
        try
        {
            do
            {
                if (results != null)
                {
                    var choice = await this.ShowPopupAsync<ResultsAction>(new GameResultsPopup(results));
                    if (choice.Result == ResultsAction.Games) await viewModel.BackToGamesCommand.ExecuteAsync(null);
                    if (choice.Result != ResultsAction.Export) return;
                }

                var format = await this.ShowPopupAsync<ExportFormat>(new ExportPopup());
                await viewModel.SaveExportAsync(format.Result);
            } while (results != null);
        }
        finally
        {
            showingDialog = false;
            if (visible) input.IsCapturing = true;
        }
    }
}
