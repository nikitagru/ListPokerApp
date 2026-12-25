using System.Drawing;
using ListPoker.Core.Model;

namespace ListPoker.Core.Tests.Model;

public class WindowBoundsTests
{
    private static readonly Rectangle Primary = new(0, 40, 1920, 1040);
    private static readonly Rectangle Secondary = new(-1600, -180, 1600, 900);

    [Fact]
    public void First_launch_centers_in_the_work_area()
    {
        WindowBounds.Restore(null, [Primary, Secondary]).Should().Be(new WindowBounds(320, 160, 1280, 800, false));
        WindowBounds.Restore(null, [new(0, 0, 1100, 700)]).Should().Be(new WindowBounds(0, 0, 1100, 700, false));
    }

    [Fact]
    public void Negative_coordinates_on_a_connected_monitor_are_valid()
    {
        var saved = new WindowBounds(-1460, -100, 1200, 760, true);
        WindowBounds.Restore(saved, [Primary, Secondary]).Should().Be(saved);
    }

    [Theory]
    [InlineData(-1460, -100)]
    [InlineData(120, -500)]
    [InlineData(1919, 300)]
    [InlineData(int.MaxValue, 100)]
    public void Lost_title_bar_returns_to_primary_without_losing_maximized_state(int x, int y)
    {
        var saved = new WindowBounds(x, y, 1200, 760, true);
        WindowBounds.Restore(saved, [Primary]).Should().Be(new WindowBounds(360, 180, 1200, 760, true));
    }

    [Fact]
    public void Oversized_window_is_still_visible_after_fitting_to_the_remaining_monitor()
    {
        var saved = new WindowBounds(-2400, 100, 3200, 1800, false);
        WindowBounds.Restore(saved, [Primary]).Should().Be(new WindowBounds(0, 40, 1920, 1040, false));
    }

    [Fact]
    public void Size_respects_minimum_even_on_a_small_display()
    {
        var saved = new WindowBounds(0, 0, 0, -20, false);
        WindowBounds.Restore(saved, [new(0, 0, 800, 600)]).Should().Be(new WindowBounds(0, 0, 1024, 640, false));
    }
}
