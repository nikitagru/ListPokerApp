using ListPoker.Core.Table;
using Font = Microsoft.Maui.Graphics.Font;

namespace ListPokerApp.Controls.ScoreTable;

internal static class TableTheme
{
    // Размеры в DIP при 100%. Кратность четырём сохраняет целые размеры при шаге 25%.
    public static ReadOnlySpan<float> ServiceWidths => [32, 32, 104];
    public static ReadOnlySpan<float> PlayerWidths => [40, 36, 44, 52];
    public const float HeaderNameHeight = 28;
    public const float HeaderColumnsHeight = 24;
    public const float RowHeight = 28;
    public const float FooterRowHeight = 28;
    public const float FontSize = 14;
    public const float SmallFontSize = 10;
    public const float CellPadding = 4;

    public static readonly Font RegularFont = new("Segoe UI");
    public static readonly Font BoldFont = new("Segoe UI", FontWeights.Bold);
    public static readonly Font SuggestedFont = new("Segoe UI", styleType: FontStyleType.Italic);
    public static readonly Color Text = Color.FromArgb("#1E2430");
    public static readonly Color MutedText = Color.FromArgb("#606A79");
    public static readonly Color GridLine = Color.FromArgb("#D3D8E0");
    public static readonly Color BlockLine = Color.FromArgb("#A9B2BF");
    public static readonly Color StageLine = Color.FromArgb("#5F6B7D");
    public static readonly Color HeaderBack = Color.FromArgb("#EBEEF3");
    public static readonly Color DealerHeaderBack = Color.FromArgb("#FFE29A");
    public static readonly Color DealerTint = Color.FromRgba(0f, 0f, 0f, 0.06f);
    public static readonly Color LeaderBack = Color.FromArgb("#D9F0DE");
    public static readonly Color ChangedScoreBack = Color.FromArgb("#CEEBDD");
    public static readonly Color Positive = Color.FromArgb("#196A32");
    public static readonly Color Negative = Color.FromArgb("#AD2020");
    public static readonly Color Focus = Color.FromArgb("#185DAA");
    public static readonly Color Error = Color.FromArgb("#C32121");
    private static readonly Color ActiveBack = Color.FromArgb("#FFF0B3");
    private static readonly Color EditingBack = Color.FromArgb("#DBEDFF");
    private static readonly Color[] StageBack = [
        Colors.White, Color.FromArgb("#EAF2FC"), Color.FromArgb("#F7F7EE"), Color.FromArgb("#EFE8FA"),
    ];

    public static Color RowBack(TableRow row) => row.Kind switch
    {
        TableRowKind.Active => ActiveBack,
        TableRowKind.Editing => EditingBack,
        _ => StageBack[(int)row.Stage],
    };
}
