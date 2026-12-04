using ListPokerApp.Services;

namespace ListPokerApp;

public partial class App : Application
{
    private readonly IWindowService windowService;

    public App(IWindowService windowService)
    {
        this.windowService = windowService;
        InitializeComponent();
        UserAppTheme = AppTheme.Light; // одна светлая тема
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new AppShell()) { Title = "Расписной покер" };
        windowService.Attach(window);
        return window;
    }
}
