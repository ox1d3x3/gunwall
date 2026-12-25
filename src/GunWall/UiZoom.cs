using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using GunWall.Services;

namespace GunWall;

/// <summary>
/// The UI size for every window GunWall opens, not only the main one (0.99.227).
/// Mahabub: the popups - the connection prompt, Review apps, the dialogs - stayed
/// at the old full size while the main window followed "UI size", so at the default
/// (which draws at 80% since 0.99.219) every popup looked oversized beside it.
///
/// A window calls <see cref="Apply"/> in its constructor. Its content is scaled the
/// way the main window's RootGrid is, and the sizes it was designed with (Width,
/// Height, minimum and maximum) are scaled with it - before the window first
/// appears, so it never opens big and then shrinks.
/// </summary>
public static class UiZoom
{
    /// <summary>The factor the main window uses now. Set by MainWindow.ApplyUiZoom.</summary>
    public static double Factor { get; private set; } = UiScale.Factor(UiScale.DefaultPercent);

    public static void Set(int percent) => Factor = UiScale.Factor(percent);

    private static readonly ConditionalWeakTable<Window, object> Scaled = new();

    /// <summary>
    /// Right-click menus, their submenus and hover tips follow the UI size too
    /// (0.99.229, Mahabub Q2 = A). Each is a popup with a visual tree of its own, so
    /// the window's transform never reached it. Registered once for the whole app;
    /// scaled as each opens, so a size changed in Settings applies to the next one.
    /// </summary>
    public static void RegisterPopups()
    {
        EventManager.RegisterClassHandler(typeof(ContextMenu), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnPopupShown));
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler(OnPopupShown));
        EventManager.RegisterClassHandler(typeof(ToolTip), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnPopupShown));
        EventManager.RegisterClassHandler(typeof(ToolTip), ToolTip.OpenedEvent, new RoutedEventHandler(OnPopupShown));
        EventManager.RegisterClassHandler(typeof(MenuItem), MenuItem.SubmenuOpenedEvent, new RoutedEventHandler(OnSubmenuOpened));
    }

    private static void OnPopupShown(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe) ScaleElement(fe);
    }

    private static void OnSubmenuOpened(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is MenuItem mi && mi.Template?.FindName("PART_Popup", mi) is Popup p && p.Child is FrameworkElement c)
                ScaleElement(c);
        }
        catch { /* a template without the part: the submenu keeps its size */ }
    }

    /// <summary>The current factor on one element; nothing changed when it has it.</summary>
    private static void ScaleElement(FrameworkElement fe)
    {
        // A menu or tip of a popup is as large as the popup, not as the main window.
        var target = fe switch { ContextMenu m => m.PlacementTarget, ToolTip t => t.PlacementTarget, _ => null };
        double f = target != null && Window.GetWindow(target) is { } w ? FactorOf(w) : Factor;
        var cur = fe.LayoutTransform as ScaleTransform;
        if (Math.Abs(f - 1.0) < 0.001)
        {
            if (cur != null) fe.LayoutTransform = Transform.Identity;
        }
        else if (cur == null || Math.Abs(cur.ScaleX - f) > 0.001)
            fe.LayoutTransform = new ScaleTransform(f, f);
    }

    /// <summary>Scales <paramref name="w"/> to the UI size when its window is created
    /// (content is set by then, also for windows built in code). <paramref name="size"/> is its
    /// size beside the main window's.</summary>
    public static void Apply(Window w, double size = 1)
    {
        w.SourceInitialized += (_, _) => ScaleNow(w, size);
    }

    /// <summary>The factor a window was scaled with; the main window's for any other.</summary>
    public static double FactorOf(Window w) => Scaled.TryGetValue(w, out var f) ? (double)f : Factor;

    private static void ScaleNow(Window w, double size)
    {
        if (Scaled.TryGetValue(w, out _)) return;
        double f = Factor * size;
        Scaled.Add(w, f);
        if (w.Content is not FrameworkElement content) return;
        try
        {
            // WPF lays a new window out one pixel wide first, and a Grid keeps the height its
            // text wrapped to there until it is measured once more. A factor of exactly 1
            // changed nothing, so nothing was: a popup 791 units high instead of 242 (0.99.253).
            MeasureAgain(content);
            if (Math.Abs(f - 1.0) < 0.001) return;
            content.LayoutTransform = new ScaleTransform(f, f);
            // The content's own margin lies outside its transform: only what is inside it scales.
            double mw = content.Margin.Left + content.Margin.Right, mh = content.Margin.Top + content.Margin.Bottom;
            double Wide(double v) => Math.Round((v - mw) * f + mw);
            double High(double v) => Math.Round((v - mh) * f + mh);
            bool autoW = w.SizeToContent is SizeToContent.Width or SizeToContent.WidthAndHeight;
            bool autoH = w.SizeToContent is SizeToContent.Height or SizeToContent.WidthAndHeight;
            if (!autoW && !double.IsNaN(w.Width)) w.Width = Wide(w.Width);
            if (!autoH && !double.IsNaN(w.Height)) w.Height = High(w.Height);
            if (w.MinWidth > 0) w.MinWidth = Wide(w.MinWidth);
            if (w.MinHeight > 0) w.MinHeight = High(w.MinHeight);
            if (!double.IsPositiveInfinity(w.MaxWidth)) w.MaxWidth = Wide(w.MaxWidth);
            if (!double.IsPositiveInfinity(w.MaxHeight)) w.MaxHeight = Math.Min(High(w.MaxHeight), SystemParameters.WorkArea.Height * 0.95);
        }
        catch (Exception ex) { DiagnosticLog.LogException("UiZoom.Apply", ex); }
    }

    private static void MeasureAgain(DependencyObject d)
    {
        (d as UIElement)?.InvalidateMeasure();
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) MeasureAgain(VisualTreeHelper.GetChild(d, i));
    }
}
