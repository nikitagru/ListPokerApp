using System.Globalization;
using ListPoker.Core.Model;

namespace ListPoker.Core.Export;

public static class ExportFileName
{
    private static readonly HashSet<char> Invalid = [.. Path.GetInvalidFileNameChars(), .. "<>:\"/\\|?*"];

    /// <summary>Общее имя для CSV и PNG без расширения, по дате начала партии.</summary>
    public static string For(Game game)
    {
        var date = game.CreatedAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var names = string.Join('-', game.Players.Select(player => player.Name));
        var chars = names.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] < ' ' || Invalid.Contains(chars[i])) chars[i] = '_';
        }

        return $"Покер {date} {new string(chars)}".TrimEnd(' ', '.');
    }
}
