using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using GunWall.Services;

namespace GunWall;

/// <summary>When a program has the internet, or a custom rule exists (0.99.263): always, only at
/// some times, or not at some times. Works on a copy; <see cref="Hours"/> is what was saved.
///
/// Nothing here pins a Height on an input - see NoteWindow.</summary>
public sealed class HoursWindow : Window
{
    private static readonly string[] Short = { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" };
    private static readonly string[] Long = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

    private sealed record Line(Grid Row, ToggleButton[] Days, TextBox From, TextBox To, Button Remove);

    private readonly List<Line> _lines = new();
    private readonly RadioButton _always, _only, _except;
    private readonly StackPanel _rows = new();
    private readonly StackPanel _times = new() { Margin = new Thickness(0, 14, 0, 0) };
    private readonly Button _add;
    private readonly TextBlock _now;
    private readonly TimeZoneInfo _zone;
    private readonly bool _rule;

    /// <summary>Null is always.</summary>
    public RuleHours? Hours { get; private set; }

    /// <param name="rule">For a custom rule rather than a program.</param>
    /// <param name="note">Why the hours do not count right now, or "".</param>
    public HoursWindow(string name, RuleHours? hours, bool rule, TimeZoneInfo zone, string note)
    {
        _rule = rule;
        _zone = zone;
        UiZoom.Apply(this);   // popups follow the UI size (0.99.227)
        Title = "Hours";
        WindowTheme.Attach(this);
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SetResourceReference(BackgroundProperty, "BgCard");

        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        var title = Text($"Hours for {name}", "TextPrimary", 22);
        title.FontWeight = FontWeights.SemiBold;
        title.MaxWidth = 440;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        head.Children.Add(title);
        head.Children.Add(new Controls.InfoTip
        {
            Text = (rule ? "Outside its hours the rule does nothing." : "Outside its hours the program is blocked, as with Block. Whether it is allowed at other times is still up to its own rule.")
                 + "\n\nA line that ends before it starts runs into the next day: Fr 22:00 to 02:00 ends on Saturday. The same time twice is a whole day.",
        });

        string group = Guid.NewGuid().ToString("N");
        RadioButton Mode(string text)
        {
            var b = new RadioButton { Content = text, GroupName = group };
            b.SetResourceReference(StyleProperty, "FilterChip");
            if (text != "Always") b.Margin = new Thickness(6, 0, 0, 0); else b.Margin = new Thickness(0);
            return b;
        }
        _always = Mode("Always");
        _only = Mode("Only at these times");
        _except = Mode("Not at these times");
        var modes = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var b in new[] { _always, _only, _except }) modes.Children.Add(b);

        _add = new Button { Content = "Add a line", HorizontalAlignment = HorizontalAlignment.Left, MinHeight = 30, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(0, 4, 0, 0) };
        _add.SetResourceReference(StyleProperty, "ActionButton");
        _add.Click += (_, _) => { AddLine(new HoursLine { Days = 31, From = 16 * 60, To = 21 * 60 }).From.Focus(); Refresh(); };
        _times.Children.Add(_rows);
        _times.Children.Add(_add);

        _now = Text("", "TextSecondary", 12.5);
        _now.Margin = new Thickness(0, 16, 0, 0);
        _now.MinWidth = 460;
        AutomationProperties.SetLiveSetting(_now, AutomationLiveSetting.Polite);

        var cancel = new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
        cancel.SetResourceReference(StyleProperty, "ActionButton");
        var save = new Button { Content = "Save", IsDefault = true };
        save.SetResourceReference(StyleProperty, "PrimaryButton");
        save.Click += (_, _) => Save();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);

        var panel = new StackPanel { Margin = new Thickness(22) };
        panel.Children.Add(head);
        panel.Children.Add(modes);
        panel.Children.Add(_times);
        panel.Children.Add(_now);
        if (note.Length > 0)
        {
            var off = Text(note, "TextTertiary", 11.5);
            off.Margin = new Thickness(0, 5, 0, 0);
            off.MaxWidth = 460;
            off.HorizontalAlignment = HorizontalAlignment.Left;
            panel.Children.Add(off);
        }
        panel.Children.Add(buttons);
        Content = panel;

        foreach (var l in hours?.Lines ?? new() { new HoursLine { Days = 31, From = 16 * 60, To = 21 * 60 } }) AddLine(l);
        (hours == null ? _always : hours.Except ? _except : _only).IsChecked = true;
        foreach (var b in new[] { _always, _only, _except }) b.Checked += (_, _) => Refresh();
        Refresh();
        Loaded += (_, _) => (hours == null ? _always : hours.Except ? _except : _only).Focus();
    }

    private static TextBlock Text(string text, string brush, double size)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        t.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return t;
    }

    private Line AddLine(HoursLine from)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        for (int i = 0; i < 5; i++) row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        void At(int column, UIElement e) { Grid.SetColumn(e, column); row.Children.Add(e); }

        var days = new ToggleButton[7];
        var week = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        for (int d = 0; d < 7; d++)
        {
            var b = days[d] = new ToggleButton { Content = Short[d], IsChecked = (from.Days >> d & 1) == 1, MinWidth = 36, Margin = new Thickness(0, 0, 4, 0), Padding = new Thickness(6, 4, 6, 5) };
            b.SetResourceReference(StyleProperty, "FilterChip");
            AutomationProperties.SetName(b, Long[d]);
            b.Click += (_, _) => Refresh();
            week.Children.Add(b);
        }
        At(0, week);

        TextBox Time(int minutes, string name)
        {
            var t = new TextBox { Text = RuleHours.Clock(minutes), MinWidth = 64, MaxLength = 8, Padding = new Thickness(10, 6, 10, 6), VerticalContentAlignment = VerticalAlignment.Center };
            t.SetResourceReference(FontFamilyProperty, "UiFont");
            AutomationProperties.SetName(t, name);
            t.TextChanged += (_, _) => Refresh();
            // "9" or "4 pm" is shown as the time it was read as.
            t.LostFocus += (_, _) => { if (Read(t.Text) is { } m) t.Text = RuleHours.Clock(m); };
            return t;
        }
        var start = Time(from.From, "From");
        var end = Time(from.To, "To");
        var to = Text("to", "TextSecondary", 12.5);
        to.Margin = new Thickness(8, 0, 8, 0);
        At(1, start);
        At(2, to);
        At(3, end);

        var glyph = new System.Windows.Shapes.Path { Width = 10, Height = 10, Stretch = Stretch.Uniform, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        glyph.SetResourceReference(System.Windows.Shapes.Path.DataProperty, "IconClose");
        glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextSecondary");
        var remove = new Button { Content = glyph, MinWidth = 34, MinHeight = 34, Padding = new Thickness(0), Margin = new Thickness(8, 0, 0, 0), ToolTip = "Remove this line" };
        remove.SetResourceReference(StyleProperty, "ActionButton");
        AutomationProperties.SetName(remove, "Remove this line");
        At(4, remove);

        var line = new Line(row, days, start, end, remove);
        remove.Click += (_, _) =>
        {
            _lines.Remove(line);
            _rows.Children.Remove(row);
            Refresh();
            _add.Focus();
        };
        _lines.Add(line);
        _rows.Children.Add(row);
        return line;
    }

    /// <summary>Minutes after midnight, or null: 16:00, 4 pm, 16. 24:00 is midnight.</summary>
    internal static int? Read(string text)
    {
        text = text.Trim();
        if (text == "24:00") return 0;
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int hour)) return hour is >= 0 and < 24 ? hour * 60 : null;
        foreach (var culture in new[] { CultureInfo.InvariantCulture, CultureInfo.CurrentCulture })
            if (TimeOnly.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out var t)) return t.Hour * 60 + t.Minute;
        return null;
    }

    private RuleHours? Chosen() => _always.IsChecked == true ? null : new RuleHours
    {
        Except = _except.IsChecked == true,
        Lines = _lines.Select(l => new HoursLine
        {
            Days = Enumerable.Range(0, 7).Sum(d => l.Days[d].IsChecked == true ? 1 << d : 0),
            From = Read(l.From.Text) ?? -1,
            To = Read(l.To.Text) ?? -1,
        }).ToList(),
    };

    private void Refresh()
    {
        var hours = Chosen();
        _times.Visibility = hours == null ? Visibility.Collapsed : Visibility.Visible;
        _add.IsEnabled = _lines.Count < RuleHours.MaxLines;
        _now.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        _now.Text = Now(hours, DateTime.UtcNow, _zone, _rule);
    }

    internal static string Now(RuleHours? hours, DateTime utc, TimeZoneInfo zone, bool rule)
    {
        if (hours == null) return rule ? "The rule is always there." : "No hours: its own rule decides at any time.";
        if (hours.Problem.Length > 0) return hours.Problem;
        var (on, until) = hours.Look(utc, zone);
        string end = until is { } u ? " until " + RuleHours.At(u, zone, utc) : ", and that never changes";
        return "Now: " + (rule ? on ? "active" : "waiting" : on ? "has internet" : "blocked") + end + ".";
    }

    private void Save()
    {
        var hours = Chosen();
        if (hours?.Problem is { Length: > 0 } why)
        {
            _now.Text = why;
            _now.SetResourceReference(TextBlock.ForegroundProperty, "BlockText");
            _lines.Select(l => Read(l.From.Text) == null ? l.From : Read(l.To.Text) == null ? l.To : null).FirstOrDefault(t => t != null)?.Focus();
            return;
        }
        Hours = hours;
        DialogResult = true;
    }
}
