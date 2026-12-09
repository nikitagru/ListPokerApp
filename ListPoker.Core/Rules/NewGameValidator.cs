using System.Collections.Immutable;
using ListPoker.Core.Model;

namespace ListPoker.Core.Rules;

/// <param name="SeatIndex">Индекс места с ошибкой, от 0. Для ошибки формы — <c>null</c>.</param>
/// <param name="Message">Сообщение для пользователя.</param>
public sealed record NewGameError(int? SeatIndex, string Message);

public static class NewGameValidator
{
    public static ImmutableArray<NewGameError> Validate(IReadOnlyList<string?> names, int? firstDealerIndex)
    {
        ArgumentNullException.ThrowIfNull(names);
        var errors = ImmutableArray.CreateBuilder<NewGameError>();
        var seatsByName = new Dictionary<string, List<int>>(PlayerNames.Comparer);

        if (names.Count is < Game.MinPlayers or > Game.MaxPlayers)
        {
            errors.Add(new(null, $"Нужно от {Game.MinPlayers} до {Game.MaxPlayers} игроков"));
        }

        for (var index = 0; index < names.Count; index++)
        {
            if (!PlayerNames.TryNormalize(names[index], out var name))
            {
                errors.Add(new(index, $"Имя должно содержать от 1 до {Player.MaxNameLength} символов"));
                continue;
            }

            if (!seatsByName.TryGetValue(name, out var seats))
            {
                seats = [];
                seatsByName.Add(name, seats);
            }

            seats.Add(index);
        }

        foreach (var seats in seatsByName.Values.Where(seats => seats.Count > 1))
        {
            foreach (var seat in seats)
            {
                errors.Add(new(seat, "Имя уже указано на другом месте"));
            }
        }

        if (firstDealerIndex is not { } dealer || dealer < 0 || dealer >= names.Count)
        {
            errors.Add(new(null, "Выберите первого раздающего"));
        }

        return errors.ToImmutable();
    }
}
