using ListPoker.Core.Services;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace ListPokerApp.Pages;

public partial class StartPage
{
    partial void InitializeGameListInput()
    {
        GamesList.HandlerChanging += (_, e) =>
        {
            if (e.OldHandler?.PlatformView is ListViewBase list)
            {
                list.PreviewKeyDown -= OnGameListKeyDown;
            }
        };
        GamesList.HandlerChanged += (_, _) =>
        {
            if (GamesList.Handler?.PlatformView is ListViewBase list)
            {
                list.PreviewKeyDown += OnGameListKeyDown;
            }
        };
    }

    private void OnGameListKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Если фокус на кнопке «Удалить», Enter обрабатывается самой кнопкой.
        if (e.Key != VirtualKey.Enter || e.OriginalSource is not ListViewItem row ||
            sender is not ListViewBase list || GamesList.ItemsSource is not IReadOnlyList<GameListItem> items)
        {
            return;
        }

        var index = list.IndexFromContainer(row);
        if (index >= 0 && index < items.Count)
        {
            e.Handled = true;
            var item = items[index];
            if (!e.KeyStatus.WasKeyDown && viewModel.OpenCommand.CanExecute(item))
            {
                viewModel.OpenCommand.Execute(item);
            }
        }
    }
}
