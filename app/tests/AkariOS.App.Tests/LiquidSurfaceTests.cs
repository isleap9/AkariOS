using AkariOS.App.Controls;

namespace AkariOS.App.Tests;

/// <summary>The memory gauge's liquid simulation (no WPF): pointer distance, slosh, push and settling.</summary>
public sealed class LiquidSurfaceTests
{
    private const double Width = 160;
    private const double Center = 80;
    private const double Radius = 80;

    private static void Run(LiquidSurface s, double seconds, bool active, double x = 0, double y = 0)
    {
        for (var t = 0.0; t < seconds; t += 1 / 60.0)
            s.Update(1 / 60.0, active, x, y, Center, Center, Radius, Width);
    }

    [Fact]
    public void Pointer_close_reaches_the_liquid_and_leaving_lets_it_go()
    {
        var s = new LiquidSurface();
        Run(s, 0.5, true, Center, Center);
        Assert.True(s.Proximity > 0.95, $"inside: {s.Proximity}");
        Run(s, 1.0, true, Center, Center + Radius + LiquidSurface.Halo + 40);
        Assert.True(s.Proximity < 0.01, $"far: {s.Proximity}");
        Run(s, 0.4, false, Center, Center);
        Assert.Equal(0, s.Proximity);
    }

    [Fact]
    public void Pointer_beside_the_circle_raises_the_liquid_on_its_side()
    {
        var s = new LiquidSurface();
        Run(s, 2.0, true, Center - Radius - 30, Center);
        var left = 0.0;
        var right = 0.0;
        for (var i = 0; i < LiquidSurface.Resolution / 2; i++)
        {
            left += s[i];
            right += s[LiquidSurface.Resolution - 1 - i];
        }
        Assert.True(left > right + 20, $"left {left:0.0} right {right:0.0}");
    }

    [Fact]
    public void Pointer_inside_presses_the_surface_down_there()
    {
        var s = new LiquidSurface();
        Run(s, 2.0, true, Center, Center);
        var mid = LiquidSurface.Resolution / 2;
        var edge = (s[2] + s[LiquidSurface.Resolution - 3]) / 2;
        Assert.True(s[mid] < -2, $"middle {s[mid]:0.0}");
        Assert.True(edge > 0, $"edge {edge:0.0}");
    }

    [Fact]
    public void Waves_settle_after_the_pointer_leaves()
    {
        var s = new LiquidSurface();
        Run(s, 1.0, true, Center, Center);
        Run(s, 5.0, false);
        var most = 0.0;
        for (var i = 0; i < LiquidSurface.Resolution; i++) most = Math.Max(most, Math.Abs(s[i]));
        Assert.True(most < 0.25, $"most {most:0.00}");
    }

    [Fact]
    public void Fast_pointer_moves_stay_finite_and_bounded()
    {
        var s = new LiquidSurface();
        var rnd = new Random(7);
        for (var frame = 0; frame < 240; frame++)
        {
            var x = rnd.NextDouble() * 400 - 120;
            var y = rnd.NextDouble() * 400 - 120;
            s.Update(1 / 60.0, true, x, y, Center, Center, Radius, Width);
            for (var i = 0; i < LiquidSurface.Resolution; i++)
            {
                Assert.False(double.IsNaN(s[i]));
                Assert.InRange(s[i], -28, 28);
            }
        }
    }
}
