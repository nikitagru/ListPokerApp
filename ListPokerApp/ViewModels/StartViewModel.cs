using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ListPoker.Core.Services;
using ListPokerApp.Services;
using Microsoft.Extensions.Logging;

namespace ListPokerApp.ViewModels;

public sealed partial class StartViewModel(
    INavigationService navigation,
    GameLibrary games,
    PlayerDirectory players,
    SettingsService settings,
    ILogger<StartViewModel> logger) : ViewModelBase
{
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    public partial bool IsReady { get; private set; }

    [ObservableProperty]
    public partial bool CanRetry { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoadMessage))]
    public partial string? LoadMessage { get; private set; }

    public bool HasLoadMessage => LoadMessage is not null;

    [RelayCommand]
    private async Task Load()
    {
        if (IsReady)
        {
            return;
        }

        IsLoading = true;
        CanRetry = false;
        LoadMessage = null;
        try
        {
            await Task.WhenAll(games.LoadAsync(), players.LoadAsync(), settings.LoadAsync());
            if (games.UnreadableCount > 0)
            {
                LoadMessage = $"Не удалось прочитать {games.UnreadableCount} игр";
                logger.LogWarning("Не удалось прочитать {UnreadableCount} игр", games.UnreadableCount);
            }

            logger.LogInformation("Данные приложения загружены");
            IsReady = true;
        }
        catch (Exception error)
        {
            logger.LogError(error, "Не удалось загрузить данные приложения");
            LoadMessage = "Не удалось загрузить данные";
            CanRetry = true;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private Task NewGame() => navigation.GoToNewGame();

    [RelayCommand]
    private Task Players() => navigation.GoToPlayers();

    // Временно, до секции 5: открыть таблицу без настоящей игры.
    [RelayCommand]
    private Task OpenGame() => navigation.GoToGame(Guid.Empty);

#if DEBUG
    [RelayCommand]
    private Task OpenPrototype() => navigation.GoToPrototype();
#endif
}
