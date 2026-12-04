namespace ListPokerApp.Services;

public interface IWindowService
{
    void Attach(Window window);
}

internal sealed class NullWindowService : IWindowService
{
    public void Attach(Window window)
    {
    }
}
