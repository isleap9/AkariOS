// The liquid gauge of the Dashboard's Memory card and the install screen: the native app's Controls/LiquidSurface.cs and
// LiquidGauge (Controls/Charts.cs) in C# 5, compiled by Add-AkariDashType (Core/TweaksLoad.ps1) with Dashboard.cs.
// Keep the physics and the drawing the same as there.
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Akari
{
    /// <summary>
    /// A 1D row of heights coupled to its neighbours, pulled back to the flat level, sloshed toward the pointer when it
    /// is near and pushed down where it sits inside the circle. Pure (no WPF) so tests can step it.
    /// </summary>
    public sealed class LiquidSurface
    {
        /// <summary>Samples across the gauge's width.</summary>
        public const int Resolution = 64;

        /// <summary>How far outside the circle (px) the pointer still pulls the liquid.</summary>
        public const double Halo = 90;

        private const double StepTime = 1.0 / 240.0; // s, fixed physics step
        private const double Wave = 9000;            // neighbour coupling, 1/s^2
        private const double Restore = 22;           // pull back to the flat level, 1/s^2
        private const double Damping = 1.9;          // 1/s
        private const double Tilt = 12;              // px at the rim when the pointer is at the circle's side
        private const double Push = 1200;            // px/s^2 under a pointer inside the circle
        private const double PushBand = 18;          // px outside the circle where the downward push fades out
        private const double Sigma = 0.085;          // width of the pointer's push, in widths of the circle's diameter
        private const double Drag = 0.25;            // 1/s, wake from pointer speed
        private const double MaxHeight = 28;         // px, safety clamp
        private const double MaxVelocity = 2400;     // px/s, safety clamp
        private const double SplashSpeed = 260;      // px/s at the middle for splash strength 1
        private const double SplashWidth = 0.12;     // width of the drop's push, in widths of the gauge

        private readonly double[] _h = new double[Resolution];
        private readonly double[] _v = new double[Resolution];
        private double _prox;
        private double _lastX = double.NaN;
        private double _pointerVx;
        private double _acc;

        /// <summary>0 (pointer far away) to 1 (pointer inside the circle), eased.</summary>
        public double Proximity { get { return _prox; } }

        /// <summary>Height above the resting surface at a sample, in px (positive is up).</summary>
        public double this[int index] { get { return _h[index]; } }

        /// <summary>
        /// A drop at the middle of the gauge: pushes the surface down there, the waves carry it out to the rim and settle
        /// on their own. Strength 1 is a gentle ripple (a phase done), 2 a bigger one (the install done).
        /// </summary>
        public void Splash(double strength)
        {
            if (strength <= 0) return;
            for (var i = 0; i < Resolution; i++)
            {
                var u = (double)i / (Resolution - 1);
                var g = Math.Exp(-0.5 * Math.Pow((u - 0.5) / SplashWidth, 2));
                _v[i] = Clamp(_v[i] - strength * SplashSpeed * g, -MaxVelocity, MaxVelocity);
            }
        }

        public void Reset()
        {
            Array.Clear(_h, 0, Resolution);
            Array.Clear(_v, 0, Resolution);
            _prox = 0;
            _lastX = double.NaN;
            _pointerVx = 0;
            _acc = 0;
        }

        /// <summary>
        /// Advances the liquid by <paramref name="seconds"/>. The pointer is in the element's coordinates; it only
        /// touches the liquid while <paramref name="pointerActive"/> is true (the window is active).
        /// </summary>
        public void Update(double seconds, bool pointerActive, double pointerX, double pointerY,
            double centerX, double centerY, double radius, double width)
        {
            if (seconds <= 0 || double.IsNaN(seconds)) return;
            seconds = Clamp(seconds, 0, 0.05);

            var target = 0.0;
            if (pointerActive && radius > 0 && width > 0)
            {
                var dx = pointerX - centerX;
                var dy = pointerY - centerY;
                var edge = Math.Sqrt(dx * dx + dy * dy) - radius;
                if (edge <= 0) target = 1;
                else if (edge < Halo) target = Smooth(1 - edge / Halo);
            }

            var rate = target > _prox ? 14.0 : 7.0;
            _prox += (target - _prox) * (1 - Math.Exp(-seconds * rate));
            if (target == 0 && _prox < 0.0005) _prox = 0;

            if (pointerActive)
            {
                if (double.IsNaN(_lastX))
                {
                    _pointerVx = 0;
                }
                else
                {
                    var raw = Clamp((pointerX - _lastX) / seconds, -1200, 1200);
                    _pointerVx += (raw - _pointerVx) * (1 - Math.Exp(-seconds * 18));
                }
                _lastX = pointerX;
            }
            else
            {
                _pointerVx = 0;
                _lastX = double.NaN;
            }

            _acc = Math.Min(_acc + seconds, 0.05);
            while (_acc >= StepTime)
            {
                _acc -= StepTime;
                StepOnce(pointerActive, pointerX, pointerY, centerX, centerY, radius, width);
            }
        }

        private void StepOnce(bool pointerActive, double pointerX, double pointerY,
            double centerX, double centerY, double radius, double width)
        {
            var prox = _prox;
            var hasPointer = pointerActive && prox > 0 && radius > 0 && width > 0;
            var nx = 0.0;
            var uPointer = 0.0;
            var press = 0.0;
            var tiltForce = 0.0;
            var pushForce = 0.0;
            var dragForce = 0.0;
            if (hasPointer)
            {
                var dx = pointerX - centerX;
                var dy = pointerY - centerY;
                var dist = Math.Sqrt(dx * dx + dy * dy);
                nx = Clamp(dx / radius, -1, 1);
                uPointer = Clamp((pointerX - (centerX - radius)) / (2 * radius), 0, 1);
                press = Clamp(1 - (dist - radius) / PushBand, 0, 1);
                press *= press;
                tiltForce = Tilt * Restore * prox * nx;
                pushForce = -Push * prox * press;
                dragForce = Drag * prox * press * _pointerVx;
            }

            for (var i = 0; i < Resolution; i++)
            {
                var h = _h[i];
                var left = i > 0 ? _h[i - 1] : _h[1];
                var right = i < Resolution - 1 ? _h[i + 1] : _h[Resolution - 2];
                var a = Wave * (left + right - 2 * h) - Damping * _v[i] - Restore * h;
                if (hasPointer)
                {
                    var u = (double)i / (Resolution - 1);
                    var x = width * u;
                    var s = Clamp((x - centerX) / radius, -1.35, 1.35);
                    var g = Math.Exp(-0.5 * Math.Pow((u - uPointer) / Sigma, 2));
                    a += tiltForce * s + (pushForce + dragForce) * g;
                }
                _v[i] = Clamp(_v[i] + a * StepTime, -MaxVelocity, MaxVelocity);
            }

            var meanH = 0.0;
            var meanV = 0.0;
            for (var i = 0; i < Resolution; i++)
            {
                _h[i] += _v[i] * StepTime;
                meanH += _h[i];
                meanV += _v[i];
            }
            meanH /= Resolution;
            meanV /= Resolution;
            for (var i = 0; i < Resolution; i++)
            {
                _h[i] = Clamp(_h[i] - meanH, -MaxHeight, MaxHeight);
                _v[i] -= meanV;
            }
        }

        private static double Smooth(double t) { return t * t * (3 - 2 * t); }

        internal static double Clamp(double v, double lo, double hi) { return v < lo ? lo : v > hi ? hi : v; }
    }

    /// <summary>
    /// Two waves rising with the percent, clipped to a circle. The surface sloshes toward the pointer when it comes near
    /// the gauge and ripples under it. Animated = false (Settings, Animation effects off): a still level.
    /// </summary>
    public sealed class LiquidGauge : FrameworkElement
    {
        public static readonly DependencyProperty PercentProperty = DependencyProperty.Register("Percent", typeof(int), typeof(LiquidGauge),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty BaseBrushProperty = DependencyProperty.Register("BaseBrush", typeof(Brush), typeof(LiquidGauge),
            new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty WaveBrushProperty = DependencyProperty.Register("WaveBrush", typeof(Brush), typeof(LiquidGauge),
            new FrameworkPropertyMetadata(Brushes.Red, FrameworkPropertyMetadataOptions.AffectsRender));

        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly LiquidSurface _surface = new LiquidSurface();
        private readonly bool _animated;
        private bool _looping;
        private double _shown = double.NaN;
        private TimeSpan _lastFrame;

        public LiquidGauge(bool animated)
        {
            _animated = animated;
            Loaded += delegate { UpdateLoop(); };
            Unloaded += delegate { StopLoop(); };
            IsVisibleChanged += delegate { UpdateLoop(); };
        }

        public int Percent { get { return (int)GetValue(PercentProperty); } set { SetValue(PercentProperty, value); } }
        public Brush BaseBrush { get { return (Brush)GetValue(BaseBrushProperty); } set { SetValue(BaseBrushProperty, value); } }
        public Brush WaveBrush { get { return (Brush)GetValue(WaveBrushProperty); } set { SetValue(WaveBrushProperty, value); } }
        public bool Animated { get { return _animated; } }
        public LiquidSurface Surface { get { return _surface; } }

        /// <summary>A drop at the middle of the liquid (Install AkariOS: a phase done, the install done).</summary>
        public void Splash(double strength) { if (_animated) _surface.Splash(strength); }

        // runs only while the gauge is on screen: another page or a hidden install screen costs no frames
        private void UpdateLoop()
        {
            if (!_animated || !IsLoaded || !IsVisible) { StopLoop(); return; }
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

        private void OnFrame(object sender, EventArgs e)
        {
            TimeSpan now = _clock.Elapsed;
            double seconds = (now - _lastFrame).TotalSeconds;
            _lastFrame = now;
            if (seconds <= 0) return;
            if (seconds > 0.25) seconds = 1 / 60.0;

            double target = LiquidSurface.Clamp(Percent, 0, 100);
            if (double.IsNaN(_shown)) _shown = target;
            else _shown += (target - _shown) * 0.12;

            double w = ActualWidth, h = ActualHeight, size = Math.Min(w, h);
            if (size > 0)
            {
                Window window = Window.GetWindow(this);
                bool active = window != null && window.IsActive;
                Point pointer = active ? Mouse.GetPosition(this) : new Point();
                _surface.Update(seconds, active, pointer.X, pointer.Y, w / 2, h / 2, size / 2, w);
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size <= 0) return;
            double cx = ActualWidth / 2, cy = ActualHeight / 2, radius = size / 2;
            Point center = new Point(cx, cy);
            dc.DrawEllipse(BaseBrush, null, center, radius, radius);
            dc.PushClip(new EllipseGeometry(center, radius, radius));
            double shown = double.IsNaN(_shown) ? Percent : _shown;
            double surface = cy + radius - 2 * radius * LiquidSurface.Clamp(shown, 0, 100) / 100.0;
            SolidColorBrush solid = WaveBrush as SolidColorBrush;
            Color color = solid != null ? solid.Color : Colors.Red;
            SolidColorBrush back = new SolidColorBrush(Color.FromArgb(0x73, color.R, color.G, color.B));
            double phase = _animated ? _clock.Elapsed.TotalSeconds * 2.12 : 0;
            DrawWave(dc, back, surface, ActualWidth, ActualHeight, -phase * 0.6, 2.0, 0.85);
            DrawWave(dc, WaveBrush, surface, ActualWidth, ActualHeight, phase, 1.4, 1.0);
            dc.Pop();
        }

        private void DrawWave(DrawingContext dc, Brush brush, double surface, double w, double h, double phase, double ambient, double scale)
        {
            StreamGeometry geo = new StreamGeometry();
            using (StreamGeometryContext ctx = geo.Open())
            {
                for (int i = 0; i < LiquidSurface.Resolution; i++)
                {
                    double x = w * i / (LiquidSurface.Resolution - 1);
                    double wave = ambient * Math.Sin(((x - w / 2) / 160.0) * Math.PI * 2 * 2 + phase);
                    double y = surface - _surface[i] * scale + wave;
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
}
