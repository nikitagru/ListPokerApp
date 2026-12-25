namespace ListPokerApp.Services;

public interface IWindowService
{
    void Attach(Window window);
    void Restore();
}

internal sealed class NullWindowService : IWindowService
{
    public void Attach(Window window)
    {
    }

    public void Restore()
    {
    }
}
