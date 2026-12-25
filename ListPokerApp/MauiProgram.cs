using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Storage;
using ListPoker.Core.Services;
using ListPoker.Core.Storage;
using ListPokerApp.Pages;
using ListPokerApp.Services;
using ListPokerApp.ViewModels;
using Microsoft.Extensions.Logging;

namespace ListPokerApp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        RegisterServices(builder.Services);
        RegisterPages(builder.Services);

#if DEBUG
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();
        app.Services.GetRequiredService<UnhandledExceptionReporter>();
        return app;
    }

    // Сервисы живут всё время работы приложения
    private static void RegisterServices(IServiceCollection services)
    {
        services.AddSingleton<INavigationService, ShellNavigationService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IAppDataLocation, AppDataLocation>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(provider =>
            new JsonFileStore(provider.GetRequiredService<IAppDataLocation>().DirectoryPath));
        services.AddSingleton<IGameStore>(provider => provider.GetRequiredService<JsonFileStore>());
        services.AddSingleton<IPlayerStore>(provider => provider.GetRequiredService<JsonFileStore>());
        services.AddSingleton<ISettingsStore>(provider => provider.GetRequiredService<JsonFileStore>());
        services.AddSingleton<GameLibrary>();
        services.AddSingleton<GameSaver>();
        services.AddSingleton<PlayerDirectory>();
        services.AddSingleton<SettingsService>();
        services.AddSingleton<IFileSaver>(FileSaver.Default);
        services.AddSingleton<GameExportService>();
        services.AddSingleton<ILoggerProvider, FileLoggerProvider>();
        services.AddSingleton<UnhandledExceptionReporter>();
#if WINDOWS
        services.AddSingleton<IPlatformInput, WindowsPlatformInput>();
        services.AddSingleton<IWindowService, WindowsWindowService>();
#else
        services.AddSingleton<IPlatformInput, NullPlatformInput>();
        services.AddSingleton<IWindowService, NullWindowService>();
#endif
    }

    // Страницы и ViewModel создаются заново при каждом переходе
    private static void RegisterPages(IServiceCollection services)
    {
        services.AddTransient<StartPage>().AddTransient<StartViewModel>();
        services.AddTransient<NewGamePage>().AddTransient<NewGameViewModel>();
        services.AddTransient<GamePage>().AddTransient<GameViewModel>();
        services.AddTransient<PlayersPage>().AddTransient<PlayersViewModel>();
        services.AddTransient<PlayerGamesPage>().AddTransient<PlayerGamesViewModel>();
#if DEBUG
        services.AddTransient<Prototype.PrototypePage>();
#endif
    }
}
