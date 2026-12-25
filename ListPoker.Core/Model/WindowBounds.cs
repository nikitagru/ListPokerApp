using System.Drawing;

namespace ListPoker.Core.Model;

/// <summary>Размер и положение окна, в пикселях экрана.</summary>
/// <param name="Width">Ширина, не меньше <see cref="MinWidth"/>.</param>
/// <param name="Height">Высота, не меньше <see cref="MinHeight"/>.</param>
/// <param name="Maximized">Окно развёрнуто на весь экран.</param>
public sealed record WindowBounds(int X, int Y, int Width, int Height, bool Maximized)
{
    public const int MinWidth = 1024;
    public const int MinHeight = 640;

    /// <summary>Рабочие области мониторов заданы в пикселях, основной экран идёт первым.</summary>
    public static WindowBounds Restore(WindowBounds? saved, IReadOnlyList<Rectangle> workAreas)
    {
        int WidthFor(Rectangle area) => Math.Clamp(saved?.Width ?? 1280, MinWidth, Math.Max(MinWidth, area.Width));
        int HeightFor(Rectangle area) => Math.Clamp(saved?.Height ?? 800, MinHeight, Math.Max(MinHeight, area.Height));

        if (saved != null)
        {
            // Должна быть доступна хотя бы часть заголовка, за которую можно перетащить окно.
            foreach (var area in workAreas)
            {
                var left = Math.Max(saved.X, area.Left);
                var right = Math.Min((long)saved.X + WidthFor(area), area.Right);
                if (right - left < 96 || saved.Y < area.Top - 8 || saved.Y > area.Bottom - 32) continue;
                return saved with { Width = WidthFor(area), Height = HeightFor(area) };
            }
        }

        var target = workAreas[0];
        var width = WidthFor(target);
        var height = HeightFor(target);
        var x = target.Left + Math.Max(0, target.Width - width) / 2;
        var y = target.Top + Math.Max(0, target.Height - height) / 2;
        return new(x, y, width, height, saved?.Maximized ?? false);
    }
}
