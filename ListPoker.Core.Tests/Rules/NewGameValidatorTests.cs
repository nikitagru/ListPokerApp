using ListPoker.Core.Rules;

namespace ListPoker.Core.Tests.Rules;

public class NewGameValidatorTests
{
    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 3)]
    [InlineData(5, 0)]
    [InlineData(6, 5)]
    public void Accepts_valid_seats_and_boundary_lengths(int count, int dealer)
    {
        var names = Enumerable.Range(1, count).Select(number => $"Игрок {number}").ToArray();
        names[0] = " А ";
        names[1] = "  " + new string('Б', 20) + "  ";

        NewGameValidator.Validate(names, dealer).Should().BeEmpty();
    }

    [Theory]
    [InlineData(2)]
    [InlineData(7)]
    public void Requires_three_to_six_seats(int count)
    {
        var names = Enumerable.Range(1, count).Select(number => $"Игрок {number}").ToArray();

        NewGameValidator.Validate(names, 0).Should().Equal(new NewGameError(null, "Нужно от 3 до 6 игроков"));
    }

    [Fact]
    public void Reports_blank_and_long_names_at_their_seats()
    {
        string?[] names = [null, " \t ", "  " + new string('В', 21) + "  ", "Дима"];

        var errors = NewGameValidator.Validate(names, 3);

        errors.Select(error => error.SeatIndex).Should().Equal(0, 1, 2);
    }

    [Fact]
    public void Reports_all_duplicate_seats_after_trimming_and_ignoring_case()
    {
        var errors = NewGameValidator.Validate([" Вика ", "Аня", "вИКА", "ВИКА ", "Боря"], 1);

        errors.Select(error => error.SeatIndex).Should().Equal(0, 2, 3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1)]
    [InlineData(3)]
    public void Requires_a_dealer_in_the_seating_order(int? dealer)
    {
        NewGameValidator.Validate(["Аня", "Боря", "Вика"], dealer)
            .Should().Equal(new NewGameError(null, "Выберите первого раздающего"));
    }
}
