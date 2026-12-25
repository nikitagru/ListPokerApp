using ListPoker.Core.Export;
using ListPoker.Core.Tests.Calculation;

namespace ListPoker.Core.Tests.Export;

public class ExportFileNameTests
{
    [Fact]
    public void Uses_creation_date_in_its_original_offset_and_seating_order()
    {
        var game = GameScript.NewGame(firstDealer: 2);
        game = game with
        {
            CreatedAt = new DateTimeOffset(2026, 10, 12, 0, 15, 0, TimeSpan.FromHours(5)),
            Players = [
                game.Players[0] with { Name = "Аня" },
                game.Players[1] with { Name = "Боря" },
                game.Players[2] with { Name = "Вика" },
            ],
        };

        ExportFileName.For(game).Should().Be("Покер 2026-10-12 Аня-Боря-Вика");
    }

    [Fact]
    public void Replaces_windows_and_control_characters_on_every_platform()
    {
        var game = GameScript.NewGame();
        game = game with
        {
            Players = [
                game.Players[0] with { Name = "А<>:\"/\\|?*" },
                game.Players[1] with { Name = "Б\0\t\u001F" },
                game.Players[2] with { Name = "В. В..." },
            ],
        };

        ExportFileName.For(game).Should().Be("Покер 2026-10-12 А_________-Б___-В. В");
    }
}
