using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GunWall;

/// <summary>
/// Where the connection popup and GunWall's notices sit, and how they come and go
/// (0.99.251).
///
/// Placed in the screen's own pixels: WPF's Left and Top are in units of whichever
/// monitor the window is on at the moment, so with two monitors at different scales a
/// position worked out for one lands elsewhere on the other.
/// </summary>
internal static class CornerCard
{
    /// <summary>Room around the card for its shadow, inside the window. A margin lies outside
    /// the element's own transform, so it is the same at every UI size.</summary>
    public const double Shadow = 16;
    private const double EdgeGap = 12;

    /// <summary>The monitor the pointer is on. Asked once, as a card opens: it stays
    /// there while its text changes, wherever the pointer goes.</summary>
    public static IntPtr MonitorUnderPointer() =>
        GetCursorPos(out var p) ? MonitorFromPoint(p, NearestMonitor) : MonitorFromPoint(default, PrimaryMonitor);

    public static (int X, int Y) Pointer() => GetCursorPos(out var p) ? (p.X, p.Y) : default;

    /// <summary>The pointer has come to the card, and does not just rest where it opened.</summary>
    public static bool PointerMoved((int X, int Y) from)
    {
        var (x, y) = Pointer();
        return Math.Abs(x - from.X) > SystemParameters.MinimumHorizontalDragDistance
            || Math.Abs(y - from.Y) > SystemParameters.MinimumVerticalDragDistance;
    }

    /// <summary>The bottom right corner of <paramref name="monitor"/>, above the taskbar -
    /// and above <paramref name="below"/> when that card is in the way.</summary>
    public static void Place(Window w, IntPtr monitor, Window? below = null)
    {
        IntPtr h = new WindowInteropHelper(w).Handle;
        if (h == IntPtr.Zero) return;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))   // unplugged since
        {
            monitor = MonitorFromPoint(default, PrimaryMonitor);
            if (!GetMonitorInfo(monitor, ref info)) return;
        }
        double scale = GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 && dpi > 0 ? dpi / 96.0 : 1;
        double width = (w.ActualWidth > 0 ? w.ActualWidth : w.Width) * scale;
        double height = (w.ActualHeight > 0 ? w.ActualHeight : 200) * scale;
        double gap = EdgeGap * scale, shadow = Shadow * scale;

        double left = info.Work.Right - gap - width + shadow;
        double top = info.Work.Bottom - gap - height + shadow;
        if (below != null && GetWindowRect(new WindowInteropHelper(below).Handle, out var other)
            && other.Left < left + width && other.Right > left && other.Top < top + height && other.Bottom > top)
            top = other.Top + shadow - gap - height + shadow;

        SetWindowPos(h, IntPtr.Zero, (int)Math.Round(Math.Max(info.Work.Left, left)), (int)Math.Round(Math.Max(info.Work.Top, top)),
                     0, 0, NoSize | NoZOrder | NoActivate);
    }

    // The design's own timings (overlay in, overlay out, section change). Nothing in
    // GunWall's chrome moves for longer than 200 ms, bounces, or leaves by moving.
    private static readonly KeySpline Settle = new(0.2, 0, 0, 1), Leave = new(0.4, 0, 1, 1);

    /// <summary>Fades in and grows the last two percent. Called as the window loads, but it
    /// moves only once the window is on screen: started at once, the first popup was three
    /// quarters visible in its first frame (0.99.253).</summary>
    public static void Enter(Window w, FrameworkElement card)
    {
        // One picture of the card moves; otherwise its text and shadow are drawn anew each frame.
        card.CacheMode = new BitmapCache(VisualTreeHelper.GetDpi(w).DpiScaleX * UiZoom.FactorOf(w)) { SnapsToDevicePixels = true };
        card.Opacity = 0.01;   // not 0, which would leave that picture undrawn until the first frame
        w.ContentRendered += (_, _) =>
        {
            card.Opacity = 1;
            if (!card.IsHitTestVisible) return;   // closed before it was on screen: already leaving
            var scale = new ScaleTransform(1, 1);
            card.RenderTransformOrigin = new Point(0.5, 0.5);
            card.RenderTransform = scale;
            card.BeginAnimation(UIElement.OpacityProperty, Curve(0, 1, 180, Settle));
            var grow = Curve(0.98, 1, 180, Settle);
            // At rest nothing is transformed or cached: moving text is drawn softer than still text.
            grow.Completed += (_, _) => { card.RenderTransform = Transform.Identity; card.CacheMode = null; };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Curve(0.98, 1, 180, Settle));
        };
    }

    /// <summary>Fades out from wherever it is, and takes no more clicks.</summary>
    public static void Exit(FrameworkElement card, Action done)
    {
        card.IsHitTestVisible = false;
        var fade = Curve(null, 0, 90, Leave);
        fade.Completed += (_, _) => done();
        card.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    /// <summary>A section opening inside a card.</summary>
    public static void Reveal(FrameworkElement section)
    {
        var shift = new TranslateTransform();
        section.RenderTransform = shift;
        section.BeginAnimation(UIElement.OpacityProperty, Curve(0, 1, 140, Settle));
        shift.BeginAnimation(TranslateTransform.YProperty, Curve(4, 0, 140, Settle));
    }

    /// <summary>The details open like a released file (0.99.256): every value under a black bar,
    /// the bars wiped off one after another, and <paramref name="mark"/> changing its word once
    /// they are gone. Everything is readable within 0.7 s, and the bars take no clicks.</summary>
    public static void Declassify(Panel file, TextBlock mark)
    {
        file.UpdateLayout();   // a bar is as wide as the value under it
        int at = 140;
        foreach (var row in file.Children.OfType<Grid>())
        {
            var value = (FrameworkElement)row.Children[1];
            var wipe = new ScaleTransform(1, 1);
            var bar = new Border
            {
                Width = value.ActualWidth + 4, Height = value.ActualHeight, Margin = new Thickness(0, 0, -2, 0),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                RenderTransformOrigin = new Point(1, 0.5), RenderTransform = wipe, IsHitTestVisible = false,
            };
            bar.SetResourceReference(Border.BackgroundProperty, "Redaction");
            row.Children.Add(bar);
            var off = Curve(1, 0, 160, Settle);
            off.BeginTime = TimeSpan.FromMilliseconds(at);
            off.Completed += (_, _) => row.Children.Remove(bar);
            wipe.BeginAnimation(ScaleTransform.ScaleXProperty, off);
            at += 60;
        }
        var word = new StringAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(at + 100), FillBehavior = FillBehavior.Stop };
        word.KeyFrames.Add(new DiscreteStringKeyFrame("CLASSIFIED", KeyTime.FromTimeSpan(TimeSpan.Zero)));
        mark.BeginAnimation(TextBlock.TextProperty, word);
    }

    private static DoubleAnimationUsingKeyFrames Curve(double? from, double to, int ms, KeySpline spline)
    {
        var a = new DoubleAnimationUsingKeyFrames();
        if (from is { } f) a.KeyFrames.Add(new DiscreteDoubleKeyFrame(f, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        a.KeyFrames.Add(new SplineDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), spline));
        return a;
    }

    private const int PrimaryMonitor = 1, NearestMonitor = 2;
    private const uint NoSize = 0x0001, NoZOrder = 0x0004, NoActivate = 0x0010;

    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo { public int Size; public NativeRect Monitor, Work; public uint Flags; }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint p);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(NativePoint p, int flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect r);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
