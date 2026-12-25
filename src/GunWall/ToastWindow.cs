using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GunWall.Services;

namespace GunWall;

/// <summary>
/// GunWall's own notification, in the corner above the taskbar (0.99.235).
///
/// The tray balloons ("GunWall is still running", "First network activity") were
/// drawn by Windows: its notification style, its colours, its Action Centre entry -
/// nothing a program can restyle. Mahabub, 2026-11-15: "the GUI is windows default
/// not our software theme". So GunWall shows these itself: the prompt's card, the
/// app's theme and font, the UI size, a short fade and rise.
///
/// It never takes the keyboard: a notice that steals focus types the next key into
/// itself. One at a time; the old one fades as a new one comes in. Clicking it opens GunWall.
/// </summary>
public sealed class ToastWindow : Window
{
    /// <summary>How long every notice stays, unless the pointer is on it (0.99.254).</summary>
    private const int LifeMs = 5000;

    private static ToastWindow? _current;

    private readonly System.Windows.Threading.DispatcherTimer _life;
    private readonly Action? _onClick;
    private readonly IntPtr _monitor = CornerCard.MonitorUnderPointer();
    private readonly (int X, int Y) _restingAt = CornerCard.Pointer();
    private readonly Grid _root;
    private readonly ScaleTransform _left = new(1, 1);
    private bool _closing;

    /// <summary>Shows a notice for five seconds. <paramref name="kind"/>
    /// is "info" or "warn". <paramref name="actionText"/> adds a button - "Undo"
    /// (0.99.241) - that runs <paramref name="onAction"/> and closes the notice. Safe
    /// to call from the UI thread only; never throws.</summary>
    public static void Show(string title, string text, string kind = "info", Action? onClick = null,
                            string? actionText = null, Action? onAction = null)
    {
        try
        {
            _current?.Dismiss();
            var t = new ToastWindow(title, text, kind, onClick, actionText, onAction);
            _current = t;
            t.Show();
        }
        catch (Exception ex) { Services.DiagnosticLog.LogException("Toast", ex); }
    }

    /// <summary>Moves the notice on screen clear of a connection popup that opened after
    /// it (0.99.241): the Undo for one answer would otherwise sit under the next popup.</summary>
    public static void Reposition()
    {
        try { _current?.Place(); } catch { }
    }

    private ToastWindow(string title, string text, string kind, Action? onClick,
                        string? actionText, Action? onAction)
    {
        _onClick = onClick;
        Title = "GunWall";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = 323;
        SizeToContent = SizeToContent.Height;
        if (TryFindResource("UiFont") is FontFamily font) FontFamily = font;

        bool warn = kind == "warn";
        _root = new Grid { Margin = new Thickness(CornerCard.Shadow) };
        // The shadow on its own empty layer, as in the prompt: it renders once.
        _root.Children.Add(new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = Res("BgElevated", Brushes.White),
            IsHitTestVisible = false,
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            { BlurRadius = 22, ShadowDepth = 4, Direction = 270, Opacity = 0.38, Color = Colors.Black },
        });

        var row = new Grid { Margin = new Thickness(11, 10.5, 6, 10.5) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var tileIcon = new System.Windows.Shapes.Path
        {
            Width = 14, Height = 14, Stretch = Stretch.Uniform,
            Stroke = Res(warn ? "WarnText" : "BlockText", Brushes.OrangeRed),
            StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Data = TryFindResource(warn ? "IconAlerts" : "IconSecurity") as Geometry,
        };
        var tile = new Border
        {
            Width = 27, Height = 27, CornerRadius = new CornerRadius(7),
            Background = Res(warn ? "WarnFill" : "AccentSoft", Brushes.Transparent),
            VerticalAlignment = VerticalAlignment.Top,
            Child = tileIcon,
        };
        row.Children.Add(tile);

        var words = new StackPanel { Margin = new Thickness(10, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock
        {
            Text = title, FontSize = 12, FontWeight = FontWeights.SemiBold, LineHeight = 17,
            Foreground = Res("TextPrimary", Brushes.Black), TextWrapping = TextWrapping.Wrap,
            MaxHeight = 51, TextTrimming = TextTrimming.CharacterEllipsis,
        });
        if (!string.IsNullOrWhiteSpace(text))
            words.Children.Add(new TextBlock
            {
                Text = text, FontSize = 11.5, LineHeight = 16, Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap, MaxHeight = 112, TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = Res("TextSecondary", Brushes.Gray),
            });
        Grid.SetColumn(words, 1);
        row.Children.Add(words);

        var close = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(7), Margin = new Thickness(-4, -3.5, -3, -3.5),
            Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Top, Cursor = Cursors.Hand, ToolTip = "Dismiss",
            Child = new System.Windows.Shapes.Path
            {
                Width = 9, Height = 9, Stretch = Stretch.Uniform, StrokeThickness = 1.6,
                Stroke = Res("TextTertiary", Brushes.Gray),
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Data = TryFindResource("IconClose") as Geometry,
            },
        };
        close.MouseEnter += (_, _) => close.Background = Res("SurfaceHover", Brushes.Transparent);
        close.MouseLeave += (_, _) => close.Background = Brushes.Transparent;
        close.MouseLeftButtonUp += (_, e) => { e.Handled = true; Dismiss(); };
        Grid.SetColumn(close, 3);
        row.Children.Add(close);

        // The action (0.99.241): "Undo" after a decision, as the prompt's own buttons;
        // the card's own click still opens GunWall.
        if (!string.IsNullOrWhiteSpace(actionText) && onAction != null)
        {
            var action = new Button
            {
                Content = new TextBlock { Text = actionText, Style = null },   // the button's own colour and size
                Height = 26, MinWidth = 50, FontSize = 11.5, Padding = new Thickness(10, 0, 10, 0), Focusable = false,
                Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center,
            };
            if (TryFindResource("PromptSecondary") is Style look) action.Style = look;
            action.Click += (_, _) =>
            {
                if (_closing) return;
                Dismiss();
                try { onAction(); } catch (Exception ex) { Services.DiagnosticLog.LogException("Toast/action", ex); }
            };
            Grid.SetColumn(action, 2);
            row.Children.Add(action);
        }

        // The time left (0.99.256): a line in the card's bottom margin that runs out.
        var time = new Grid { Height = 2, Margin = new Thickness(12, 0, 12, 3), VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
        time.Children.Add(new Border { CornerRadius = new CornerRadius(1), Background = Res("BorderBrush", Brushes.LightGray) });
        time.Children.Add(new Border { CornerRadius = new CornerRadius(1), Background = tileIcon.Stroke, RenderTransform = _left });
        var face = new Grid();
        face.Children.Add(row);
        face.Children.Add(time);

        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = Res("BgElevated", Brushes.White),
            BorderBrush = Res("BorderBrush", Brushes.LightGray),
            BorderThickness = new Thickness(1),
            Child = face,
            Cursor = onClick != null ? Cursors.Hand : Cursors.Arrow,
        };
        card.MouseLeftButtonUp += (_, _) =>
        {
            Dismiss();
            try { _onClick?.Invoke(); } catch (Exception ex) { Services.DiagnosticLog.LogException("Toast/click", ex); }
        };
        _root.Children.Add(card);
        Content = _root;
        UiZoom.Apply(this, UiScale.Notice);   // follows the UI size, like every popup

        _life = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(LifeMs) };
        _life.Tick += (_, _) => Dismiss();
        // Reading it is not ignoring it: the clock stops while the pointer is on it. A pointer
        // still resting where the popup's button was has not come to read; that notice never left.
        MouseMove += (_, _) => { if (PointerMoved()) Hold(); };
        MouseLeave += (_, _) => { if (!_closing) Run(); };

        SourceInitialized += (_, _) => { MakeNonActivating(); Place(); };
        ContentRendered += (_, _) => Place();
        SizeChanged += (_, _) => Place();
        DpiChanged += (_, _) => Place();
        Loaded += (_, _) => { Place(); if (Animate) CornerCard.Enter(this, _root); Run(); };
        Closed += (_, _) => { _life.Stop(); if (_current == this) _current = null; };
    }

    /// <summary>The corner of the screen the pointer was on when it opened, above the
    /// taskbar - and above a connection prompt if one is open there, never over it. One that is
    /// fading out after its answer is no longer in the way.</summary>
    private void Place()
    {
        try { CornerCard.Place(this, _monitor, Application.Current.Windows.OfType<AlertWindow>().FirstOrDefault(a => a.IsVisible && a.IsHitTestVisible)); }
        catch (Exception ex) { Services.DiagnosticLog.LogException("Toast/place", ex); }
    }

    /// <summary>Starts the five seconds, and the line that shows them.</summary>
    private void Run()
    {
        if (_life.IsEnabled) return;
        _life.Start();
        AnimationTimeline drain;
        if (Animate)
            // Not before the card has arrived: until then it moves as one picture.
            drain = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(LifeMs - 180)) { BeginTime = TimeSpan.FromMilliseconds(180) };
        else
        {
            // Animation effects are off in Windows: a step a second.
            var steps = new DoubleAnimationUsingKeyFrames();
            for (int s = 0; s <= LifeMs / 1000; s++) steps.KeyFrames.Add(new DiscreteDoubleKeyFrame(1 - s * 1000.0 / LifeMs, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(s))));
            drain = steps;
        }
        Timeline.SetDesiredFrameRate(drain, 60);
        _left.BeginAnimation(ScaleTransform.ScaleXProperty, drain);
    }

    /// <summary>The pointer is on it: the line fills again, as the full time starts when it leaves.</summary>
    private void Hold()
    {
        if (!_life.IsEnabled) return;
        _life.Stop();
        _left.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(Animate ? 120 : 0)));
    }

    private bool PointerMoved()
    {
        var (x, y) = CornerCard.Pointer();
        return Math.Abs(x - _restingAt.X) > SystemParameters.MinimumHorizontalDragDistance
            || Math.Abs(y - _restingAt.Y) > SystemParameters.MinimumVerticalDragDistance;
    }

    private static bool Animate => SystemParameters.ClientAreaAnimation;

    private void Dismiss()
    {
        if (_closing) return;
        _closing = true;
        _life.Stop();
        if (!Animate) { CloseNow(); return; }
        CornerCard.Exit(_root, CloseNow);
    }

    private void CloseNow()
    {
        _closing = true;
        try { Close(); } catch { }
    }

    /// <summary>WS_EX_NOACTIVATE: clicking it does not take the keyboard from the app
    /// in use. WS_EX_TOOLWINDOW: it is not an Alt+Tab entry.</summary>
    private void MakeNonActivating()
    {
        try
        {
            IntPtr h = new WindowInteropHelper(this).Handle;
            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
        }
        catch { }
    }

    private Brush Res(string key, Brush fallback) =>
        TryFindResource(key) as Brush ?? Application.Current?.TryFindResource(key) as Brush ?? fallback;

    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x00000080;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
}
