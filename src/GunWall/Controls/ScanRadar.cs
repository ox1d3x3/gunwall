using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace GunWall.Controls;

/// <summary>
/// The radar above the device list while the network is scanned (0.99.278). A dot appears
/// when its device answers, at the angle of its address, and lights up as the beam passes.
/// It is drawn only while a scan runs and it is on screen. With Windows' animation effects
/// off there is no beam and the dots stand still.
/// </summary>
public sealed class ScanRadar : FrameworkElement
{
    private const double TurnSeconds = 2.4, TailDegrees = 80, PingSeconds = 0.7;

    private readonly VisualCollection _layers;
    private readonly DrawingVisual _rings = new(), _beam = new(), _dots = new();
    private readonly RotateTransform _turn = new();
    private readonly List<(string Ip, bool Gateway, double Angle, double Reach, double Since)> _devices = new();
    private readonly Stopwatch _clock = new();
    private Color _line, _ink, _brand;
    private bool _running;

    public ScanRadar()
    {
        _layers = new VisualCollection(this) { _rings, _beam, _dots };
        _beam.Transform = _turn;
        IsHitTestVisible = false;
        IsVisibleChanged += (_, _) => UpdateHook();
        SizeChanged += (_, _) => Draw();
    }

    public bool Motion { get; set; } = SystemParameters.ClientAreaAnimation;
    public bool Moving { get; private set; }
    public int Dots => _devices.Count;

    protected override int VisualChildrenCount => _layers.Count;
    protected override Visual GetVisualChild(int index) => _layers[index];

    public void Start()
    {
        _devices.Clear();
        _running = true;
        _clock.Restart();
        UpdateHook();
        Draw();
    }

    public void Stop()
    {
        _running = false;
        UpdateHook();
    }

    public void Add(string ip, bool gateway)
    {
        if (!_running || _devices.Any(d => d.Ip == ip)) return;
        var parts = ip.Split('.').Select(p => int.TryParse(p, out int n) ? n : 0).ToArray();
        int last = parts[^1], net = parts.Length > 2 ? parts[^2] : 0;
        // The angle is the address; the distance only keeps neighbours apart, and is the same every time.
        _devices.Add((ip, gateway, last * 360.0 / 256, 0.36 + (last * 37 + net * 11) % 53 / 100.0, _clock.Elapsed.TotalSeconds));
        if (!Moving) DrawDots();
    }

    private void UpdateHook()
    {
        bool move = _running && IsVisible && Motion;
        if (move == Moving) return;
        Moving = move;
        if (move) CompositionTarget.Rendering += OnFrame; else CompositionTarget.Rendering -= OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        _turn.Angle = Beam;
        DrawDots();
    }

    private double Beam => _clock.Elapsed.TotalSeconds / TurnSeconds * 360 % 360;
    private double Radius => Math.Max(0, Math.Min(ActualWidth, ActualHeight) / 2 - 1);
    private Point Centre => new(ActualWidth / 2, ActualHeight / 2);
    private Color Colour(string key) => (TryFindResource(key) as SolidColorBrush)?.Color ?? Colors.Gray;
    private static SolidColorBrush Brush(Color c, double alpha) => new(Color.FromArgb((byte)(255 * alpha), c.R, c.G, c.B));

    private Point At(double degrees, double distance)
    {
        double a = degrees * Math.PI / 180;
        return new Point(Centre.X + Math.Sin(a) * distance, Centre.Y - Math.Cos(a) * distance);
    }

    private void Draw()
    {
        if (Radius <= 0) return;
        (_line, _ink, _brand) = (Colour("BorderBrush"), Colour("TextPrimary"), Colour("BlockText"));
        double r = Radius;
        using (var dc = _rings.RenderOpen())
        {
            var pen = new Pen(Brush(_line, 1), 1);
            foreach (double part in new[] { 1, 0.67, 0.34 }) dc.DrawEllipse(null, pen, Centre, r * part, r * part);
            dc.DrawLine(pen, At(0, r), At(180, r));
            dc.DrawLine(pen, At(90, r), At(270, r));
            dc.DrawEllipse(Brush(_ink, 1), null, Centre, 2.5, 2.5);
        }
        (_turn.CenterX, _turn.CenterY) = (Centre.X, Centre.Y);
        using (var dc = _beam.RenderOpen())
            if (Motion)
            {
                const int slices = 40;
                for (int i = 0; i < slices; i++)
                {
                    var wedge = new StreamGeometry();
                    using (var g = wedge.Open())
                    {
                        g.BeginFigure(Centre, true, true);
                        g.LineTo(At(-TailDegrees * (i + 1) / slices, r), false, false);
                        g.ArcTo(At(-TailDegrees * i / slices, r), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
                    }
                    double left = 1 - (double)i / slices;
                    dc.DrawGeometry(Brush(_brand, 0.32 * left * left), null, wedge);
                }
                dc.DrawLine(new Pen(Brush(_brand, 0.9), 1.5), Centre, At(0, r));
            }
        DrawDots();
    }

    private void DrawDots()
    {
        double now = _clock.Elapsed.TotalSeconds, beam = Beam;
        using var dc = _dots.RenderOpen();
        foreach (var d in _devices)
        {
            var at = At(d.Angle, d.Reach * Radius);
            double passed = Motion ? (beam - d.Angle + 360) % 360 / 360 : 0, age = (now - d.Since) / PingSeconds;
            dc.DrawEllipse(Brush(_ink, 1 - 0.6 * passed), null, at, 3.5, 3.5);
            if (d.Gateway) dc.DrawEllipse(null, new Pen(Brush(_ink, 1 - 0.6 * passed), 1.2), at, 7, 7);
            if (Motion && age < 1) dc.DrawEllipse(null, new Pen(Brush(_brand, 1 - age), 1.5), at, 4 + 14 * age, 4 + 14 * age);
        }
    }
}
