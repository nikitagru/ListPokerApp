namespace ListPoker.Core.Model;

internal static class PlayerNames
{
    public static StringComparer Comparer { get; } = StringComparer.OrdinalIgnoreCase;

    public static bool TryNormalize(string? name, out string trimmed)
    {
        trimmed = name?.Trim() ?? string.Empty;
        return trimmed.Length is >= 1 and <= Player.MaxNameLength;
    }
}
