using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using GunWall.Services;

namespace GunWall;

/// <summary>
/// What a profile changes, before it replaces the one in use (0.99.271): Import profile,
/// Restore a backup and Load a saved profile. Nothing has happened while it is open.
/// Cancel is what Enter and Esc press. Built in code like ReviewAppsWindow.
/// </summary>
public sealed class ImportPreviewWindow : Window
{
    /// <summary>Rows drawn in one group. More say nothing new and make the window slow to open.</summary>
    private const int MaxRows = 100;

    /// <param name="question">The title, such as: Load "Work"?</param>
    /// <param name="action">What the button that goes on does: Import, Restore or Load.</param>
    public ImportPreviewWindow(string question, string action, IReadOnlyList<ProfileChange> changes)
    {
        UiZoom.Apply(this);   // popups follow the UI size (0.99.227)
        Title = action + " - GunWall";
        WindowTheme.Attach(this);
        Width = 620;
        SizeToContent = SizeToContent.Height;
        MaxHeight = Math.Max(360, SystemParameters.WorkArea.Height * 0.8);
        ResizeMode = ResizeMode.CanResizeWithGrip;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Background = Res("BgCard", Brushes.White);

        var root = new DockPanel { Margin = new Thickness(22, 18, 22, 18), LastChildFill = true };
        bool same = changes.Count == 0;
        int looser = changes.Count(c => c.Looser);

        var head = new StackPanel { Margin = new Thickness(0, 0, 0, same ? 4 : 12) };
        head.Children.Add(Line(question, 18, "TextPrimary", bold: true));
        head.Children.Add(Line(same
            ? "It is the same as what you have now. There is nothing to change."
            : "This replaces all your rules and settings. To be able to go back, cancel and use Back up now first.", 13, "TextSecondary", top: 4));
        if (!same)
            head.Children.Add(Line($"{changes.Count:N0} {(changes.Count == 1 ? "change" : "changes")}"
                + (looser == 0 ? "" : $", {looser:N0} {(looser == 1 ? "makes" : "make")} protection looser"), 13, looser > 0 ? "WarnText" : "TextPrimary", bold: true, top: 10));
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);

        // Footer before the list, so DockPanel gives the list what is left.
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        if (!same)
        {
            var go = new Button { Content = action, MinWidth = 90 };
            if (TryFindResource("ActionButton") is Style a) go.Style = a;
            go.Click += (_, _) => DialogResult = true;
            footer.Children.Add(go);
        }
        // The default is the button in the brand colour, as in ThemedMessageBox.
        var cancel = new Button { Content = same ? "Close" : "Cancel", MinWidth = 90, Margin = new Thickness(8, 0, 0, 0), IsDefault = true, IsCancel = true };
        if (TryFindResource("PrimaryButton") is Style s) cancel.Style = s;
        footer.Children.Add(cancel);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        if (!same)
        {
            var list = new StackPanel();
            foreach (var group in changes.GroupBy(c => c.Group))
            {
                var title = Line($"{group.Key.ToUpperInvariant()} ({group.Count():N0})", 11.5, "TextSecondary", bold: true, top: list.Children.Count == 0 ? 0 : 18);
                AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
                list.Children.Add(title);
                foreach (var c in group.Take(MaxRows)) list.Children.Add(Row(c));
                if (group.Count() > MaxRows) list.Children.Add(Line($"and {group.Count() - MaxRows:N0} more", 12, "TextSecondary", top: 8));
            }
            var scroll = new ScrollViewer
            {
                Content = list,
                Focusable = true,   // the arrow keys scroll it
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 14, 0),
                FocusVisualStyle = TryFindResource("FocusRing") as Style,
            };
            AutomationProperties.SetName(scroll, "Changes");
            root.Children.Add(scroll);
        }

        Content = root;
        Loaded += (_, _) => cancel.Focus();
    }

    private UIElement Row(ProfileChange c)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        if (c.Looser)
        {
            // Not by its colour alone.
            var mark = new TextBlock
            {
                Text = "\uE7BA",
                FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 13,
                Foreground = Res("WarnText", Brushes.DarkGoldenrod),
                Margin = new Thickness(0, 2, 0, 0),
                ToolTip = "Makes protection looser",
            };
            AutomationProperties.SetName(mark, "Makes protection looser");
            grid.Children.Add(mark);
        }

        var what = new StackPanel { Margin = new Thickness(0, 0, 14, 0) };
        what.Children.Add(Line(c.Name, 13, "TextPrimary"));
        if (c.Detail.Length > 0 && c.Detail != c.Name) what.Children.Add(Line(c.Detail, 11.5, "TextSecondary", top: 1));
        Grid.SetColumn(what, 1);
        grid.Children.Add(what);

        var change = Line(c.Change, 13, c.Looser ? "WarnText" : "TextPrimary");
        Grid.SetColumn(change, 2);
        grid.Children.Add(change);

        return new Border
        {
            Child = grid,
            Padding = new Thickness(0, 8, 0, 8),
            BorderThickness = new Thickness(0, 0, 0, 1),
            BorderBrush = Res("Divider", Brushes.LightGray),
        };
    }

    private TextBlock Line(string text, double size, string brush, bool bold = false, double top = 0) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
        Foreground = Res(brush, Brushes.Gray),
        Margin = new Thickness(0, top, 0, 0),
    };

    /// <summary>A theme brush, or a plain fallback (see NoteWindow.Res).</summary>
    private Brush Res(string key, Brush fallback) =>
        TryFindResource(key) as Brush
        ?? Application.Current?.TryFindResource(key) as Brush
        ?? fallback;
}
