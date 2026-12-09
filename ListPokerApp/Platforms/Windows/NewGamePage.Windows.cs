using Microsoft.UI.Xaml.Controls;

namespace ListPokerApp.Pages;

public partial class NewGamePage
{
    private bool initialNameFocused;

    partial void FocusInitialName(Entry entry)
    {
        entry.Dispatcher.Dispatch(() =>
        {
            if (!initialNameFocused)
            {
                initialNameFocused = entry.Focus();
            }
        });
    }

    partial void PrioritizeNameTabStop(Entry entry)
    {
        if (entry.Handler?.PlatformView is TextBox textBox)
        {
            textBox.TabIndex = 0;
        }
    }
}
