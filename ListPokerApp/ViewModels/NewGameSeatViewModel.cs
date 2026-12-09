using System.Collections.Immutable;
using CommunityToolkit.Mvvm.ComponentModel;
using ListPoker.Core.Model;

namespace ListPokerApp.ViewModels;

public sealed partial class NewGameSeatViewModel(NewGameViewModel form) : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMoveUp))]
    public partial int Number { get; internal set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasName))]
    public partial string? Name { get; set; }

    [ObservableProperty]
    public partial bool IsDealer { get; internal set; }

    [ObservableProperty]
    public partial bool CanMoveDown { get; internal set; }

    [ObservableProperty]
    public partial bool CanRemove { get; internal set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; internal set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSuggestions), nameof(SuggestionsHeight))]
    public partial ImmutableArray<Player> Suggestions { get; internal set; } = [];

    public bool CanMoveUp => Number > 1;
    public bool HasName => !string.IsNullOrWhiteSpace(Name);
    public bool HasError => Error is not null;
    public bool HasSuggestions => !Suggestions.IsEmpty;
    public int SuggestionsHeight => Math.Min(Suggestions.Length, 3) * 40;
    internal bool NameEdited { get; private set; }

    partial void OnNameChanged(string? value)
    {
        NameEdited = true;
        form.OnSeatNameChanged(this);
    }
}
