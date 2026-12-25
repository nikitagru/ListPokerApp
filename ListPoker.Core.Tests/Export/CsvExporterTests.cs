using System.Text;
using ListPoker.Core.Calculation;
using ListPoker.Core.Export;
using ListPoker.Core.Model;
using ListPoker.Core.Tests.Calculation;

namespace ListPoker.Core.Tests.Export;

public class CsvExporterTests
{
    [Fact]
    public void Full_game_matches_reference_including_bom_and_line_endings()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds);
        game = game with
        {
            Players = [
                game.Players[0] with { Name = "Аня" },
                game.Players[1] with { Name = "Боря" },
                game.Players[2] with { Name = "Вика" },
            ],
        };

        var expected = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestData", "export-3-players.csv"));
        var actual = Export(game);

        actual.Should().StartWith(new byte[] { 0xEF, 0xBB, 0xBF });
        actual.Should().Equal(expected);
    }

    [Fact]
    public void Early_finish_keeps_partial_input_and_scores_only_closed_rounds()
    {
        var game = GameScript.NewGame().Play(ThreePlayerGame.Rounds[..1])
            .Enter(1, false, "1*/1", "0/", "0/") with { FinishedEarly = true };

        var lines = Lines(game);

        lines.Should().HaveCount(31);
        lines[1].Should().Be("1;1;А;0;0;0;5;5;0;1;0;2;2;0;0;0;5;5");
        lines[2].Should().Be("2;2;Б;1;1;1;;;0;;0;;;0;;0;;");
        lines[28].Should().Be("28;12;А;;;1;;;;;1;;;;;1;;");
        lines[^2].Should().Be("Счёт;;;;;;;5;;;;;2;;;;;5");
        lines[^1].Should().Be("Место;;;;;;;1;;;;;3;;;;;1");
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void New_game_has_fixed_width_zero_totals_and_blank_places(int players)
    {
        var game = GameScript.NewGame(players, firstDealer: players - 1);
        var lines = Lines(game);
        lines.Should().HaveCount(game.Rounds.Length + 3);
        foreach (var line in lines) line.Split(';').Should().HaveCount(3 + 5 * players);
        lines[1].Split(';')[2].Should().Be(game.Players[^1].Name);
        lines[^2].Should().Be("Счёт;;" + string.Concat(Enumerable.Repeat(";;;;;0", players)));
        lines[^1].Should().Be("Место" + new string(';', 2 + 5 * players));
    }

    [Fact]
    public void Names_are_escaped_in_each_header_and_in_the_dealer_column()
    {
        var game = GameScript.NewGame();
        game = game with
        {
            Players = [
                game.Players[0] with { Name = "А;\"Б\"" },
                game.Players[1] with { Name = "В\nГ" },
                game.Players[2] with { Name = "Д\rЕ" },
            ],
        };

        var text = Encoding.UTF8.GetString(Export(game));
        text.Should().Contain("\"А;\"\"Б\"\" З\";\"А;\"\"Б\"\" В\"").And.Contain("\"А;\"\"Б\"\" Счёт\"");
        text.Should().Contain("1;1;\"А;\"\"Б\"\"\";");
        text.Should().Contain("\"В\nГ Оч\"").And.Contain("2;2;\"В\nГ\";");
        text.Should().Contain("\"Д\rЕ Тёмная\"").And.Contain("3;3;\"Д\rЕ\";");
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+123")]
    [InlineData("-1")]
    [InlineData("@имя")]
    public void Spreadsheet_formula_prefixes_are_escaped_only_in_names(string name)
    {
        var game = GameScript.NewGame().Enter(0, true, "1/0", "1/1", "0/0");
        game = game with { Players = game.Players.SetItem(0, game.Players[0] with { Name = name }) };
        var lines = Lines(game);
        lines[0].Should().Contain($";'{name} З;");
        lines[1].Should().StartWith($"1;1;'{name};1;0;0;-10;-10;");
    }

    private static byte[] Export(Game game)
    {
        using var output = new MemoryStream();
        CsvExporter.Write(game, GameCalculator.Calculate(game), output);
        output.CanWrite.Should().BeTrue();
        return output.ToArray();
    }

    private static string[] Lines(Game game) =>
        Encoding.UTF8.GetString(Export(game)).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
}
