using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace AkariOS.App.Controls;

/// <summary>The Dashboard's CPU chart: history values 0-100 as a red line with a soft wide underlay.</summary>
public sealed class CpuChart : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(IReadOnlyList<double>), typeof(CpuChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush), typeof(Brush), typeof(CpuChart),
        new FrameworkPropertyMetadata(Brushes.Red, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? Values { get => (IReadOnlyList<double>?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public Brush LineBrush { get => (Brush)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var values = Values;
        var w = ActualWidth;
        var h = ActualHeight;
        if (values is not { Count: > 1 } || w <= 0 || h <= 0) return;
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            for (var i = 0; i < values.Count; i++)
            {
                var x = w * i / (values.Count - 1);
                var v = Math.Clamp(values[i], 0, 100) / 100.0;
                var y = h - h * v * 0.92 - h * 0.04;
                if (i == 0) ctx.BeginFigure(new Point(x, y), false, false);
                else ctx.LineTo(new Point(x, y), true, true);
            }
        }
        geo.Freeze();
        if (LineBrush is not SolidColorBrush solid) return;
        Brush WithOpacity(byte alpha) => new SolidColorBrush(Color.FromArgb(alpha, solid.Color.R, solid.Color.G, solid.Color.B)) { };
        var back = WithOpacity(64);
        var penBack = new Pen(back, 10) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        var penFront = new Pen(LineBrush, 2.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        dc.DrawGeometry(null, penBack, geo);
        dc.DrawGeometry(null, penFront, geo);
    }
}

/// <summary>
/// The Dashboard's circular memory liquid gauge: two red waves rising with the percent, clipped to a circle. The
/// surface is simulated, so it sloshes toward the pointer when it comes near the gauge and ripples under it.
/// </summary>
public sealed class LiquidGauge : FrameworkElement
{
    public static readonly DependencyProperty PercentProperty = DependencyProperty.Register(
        nameof(Percent), typeof(int), typeof(LiquidGauge),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty BaseBrushProperty = DependencyProperty.Register(
        nameof(BaseBrush), typeof(Brush), typeof(LiquidGauge),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty WaveBrushProperty = DependencyProperty.Register(
        nameof(WaveBrush), typeof(Brush), typeof(LiquidGauge),
        new FrameworkPropertyMetadata(Brushes.Red, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private readonly LiquidSurface _surface = new();
    private bool _looping;
    private double _shown = double.NaN;
    private TimeSpan _lastFrame;

    public LiquidGauge()
    {
        Loaded += (_, _) => StartLoop();
        Unloaded += (_, _) => StopLoop();
    }

    private void StartLoop()
    {
        if (_looping) return;
        _looping = true;
        _lastFrame = _clock.Elapsed;
        CompositionTarget.Rendering += OnFrame;
    }

    private void StopLoop()
    {
        if (!_looping) return;
        _looping = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = _clock.Elapsed;
        var seconds = (now - _lastFrame).TotalSeconds;
        _lastFrame = now;
        if (seconds <= 0) return;
        if (seconds > 0.25) seconds = 1 / 60.0;

        var target = Math.Clamp(Percent, 0, 100);
        if (double.IsNaN(_shown)) _shown = target;
        else _shown += (target - _shown) * 0.12;

        var w = ActualWidth;
        var h = ActualHeight;
        var size = Math.Min(w, h);
        if (w > 0 && h > 0 && size > 0)
        {
            var active = IsVisible && Window.GetWindow(this) is { IsActive: true };
            var pointer = active ? Mouse.GetPosition(this) : default;
            _surface.Update(seconds, active, pointer.X, pointer.Y, w / 2, h / 2, size / 2, w);
        }
        InvalidateVisual();
    }

    public int Percent { get => (int)GetValue(PercentProperty); set => SetValue(PercentProperty, value); }
    public Brush BaseBrush { get => (Brush)GetValue(BaseBrushProperty); set => SetValue(BaseBrushProperty, value); }
    public Brush WaveBrush { get => (Brush)GetValue(WaveBrushProperty); set => SetValue(WaveBrushProperty, value); }

    /// <summary>A drop at the middle of the liquid (Install AkariOS: a phase done, the install done).</summary>
    public void Splash(double strength = 1) => _surface.Splash(strength);

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;
        var cx = ActualWidth / 2;
        var cy = ActualHeight / 2;
        var radius = size / 2;
        var center = new Point(cx, cy);
        dc.DrawEllipse(BaseBrush, null, center, radius, radius);
        dc.PushClip(new EllipseGeometry(center, radius, radius));
        var shown = double.IsNaN(_shown) ? Percent : _shown;
        var ratio = Math.Clamp(shown, 0, 100) / 100.0;
        var surface = cy + radius - 2 * radius * ratio;
        var color = WaveBrush is SolidColorBrush solid ? solid.Color : Colors.Red;
        var back = new SolidColorBrush(Color.FromArgb(0x73, color.R, color.G, color.B));
        var phase = _clock.Elapsed.TotalSeconds * 2.12;
        DrawWave(dc, back, surface, ActualWidth, ActualHeight, -phase * 0.6, 2.0, 0.85);
        DrawWave(dc, WaveBrush, surface, ActualWidth, ActualHeight, phase, 1.4, 1.0);
        dc.Pop();
    }

    private void DrawWave(DrawingContext dc, Brush brush, double surface, double w, double h, double phase, double ambient, double scale)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            for (var i = 0; i < LiquidSurface.Resolution; i++)
            {
                var x = w * i / (LiquidSurface.Resolution - 1);
                var dx = x - w / 2;
                var wave = ambient * Math.Sin((dx / 160.0) * Math.PI * 2 * 2 + phase);
                var y = surface - _surface[i] * scale + wave;
                if (i == 0) ctx.BeginFigure(new Point(x, y), true, true);
                else ctx.LineTo(new Point(x, y), true, true);
            }
            ctx.LineTo(new Point(w, h), true, true);
            ctx.LineTo(new Point(0, h), true, true);
        }
        geo.Freeze();
        dc.DrawGeometry(brush, null, geo);
    }
}
