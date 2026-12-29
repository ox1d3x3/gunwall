using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace GunWall.Controls;

/// <summary>Which lifecycle state a table is in. Section 10.</summary>
public enum TablePhase
{
    /// <summary>Data is current. What shows depends on whether there are rows,
    /// and whether a filter is narrowing them — see <see cref="Table"/>.</summary>
    Ready,
    /// <summary>A fetch is in flight and has never completed. Skeleton rows.</summary>
    Loading,
    /// <summary>The last attempt failed. Error block with a retry.</summary>
    Error,
}

/// <summary>
/// Table lifecycle, as attached properties on the ListView.
///
/// WHY A STATE MACHINE AND NOT A TRIGGER
///
/// "No rows" is three different situations wearing one appearance:
///
///   - nothing has loaded yet          -> skeleton, because the table is working
///   - the load failed                 -> error, because something needs doing
///   - there genuinely is nothing      -> empty, and on several of these screens
///                                        that is the GOOD outcome
///
/// and a fourth once a filter exists: rows are there, the query hides them.
///
/// A trigger on HasItems cannot tell these apart, and guessing wrong is not a
/// cosmetic mistake. Showing "No alerts. That is the good outcome." over a table
/// that is still reading the kernel buffer tells someone their machine is quiet
/// when nobody has looked yet. On a firewall that is the wrong answer to give
/// confidently.
///
/// So the phase is stated explicitly by whoever owns the data, and the two
/// derived cases — empty versus no-results — come from whether a query is set.
///
/// DELIBERATELY DEFAULTING TO Ready
///
/// A table nobody has wired up behaves exactly as it did before: rows, or the
/// empty message. Wiring Loading and Error is opt-in per screen, because a
/// screen that populates in one synchronous pass has no loading state to show
/// and pretending otherwise would add a flicker for nothing.
/// </summary>
public static class Table
{
    /// <summary>Lifecycle phase. Set by whatever owns the fetch.</summary>
    public static readonly DependencyProperty PhaseProperty =
        DependencyProperty.RegisterAttached(
            "Phase", typeof(TablePhase), typeof(Table),
            new PropertyMetadata(TablePhase.Ready));

    public static void SetPhase(DependencyObject o, TablePhase v) => o.SetValue(PhaseProperty, v);
    public static TablePhase GetPhase(DependencyObject o) => (TablePhase)o.GetValue(PhaseProperty);

    /// <summary>The active filter text, or empty. Distinguishes "nothing here"
    /// from "nothing matches", which need different words and different
    /// remedies — one is a state of the world, the other is undone by clearing
    /// a box.</summary>
    public static readonly DependencyProperty QueryProperty =
        DependencyProperty.RegisterAttached(
            "Query", typeof(string), typeof(Table),
            new PropertyMetadata(""));

    public static void SetQuery(DependencyObject o, string v) => o.SetValue(QueryProperty, v ?? "");
    public static string GetQuery(DependencyObject o) => (string)o.GetValue(QueryProperty) ?? "";

    /// <summary>Message for the empty state. What this table means by nothing.</summary>
    public static readonly DependencyProperty EmptyTextProperty =
        DependencyProperty.RegisterAttached(
            "EmptyText", typeof(string), typeof(Table), new PropertyMetadata(""));

    public static void SetEmptyText(DependencyObject o, string v) => o.SetValue(EmptyTextProperty, v);
    public static string GetEmptyText(DependencyObject o) => (string)o.GetValue(EmptyTextProperty);

    /// <summary>Short heading above the empty message.</summary>
    public static readonly DependencyProperty EmptyTitleProperty =
        DependencyProperty.RegisterAttached(
            "EmptyTitle", typeof(string), typeof(Table), new PropertyMetadata("Nothing here yet"));

    public static void SetEmptyTitle(DependencyObject o, string v) => o.SetValue(EmptyTitleProperty, v);
    public static string GetEmptyTitle(DependencyObject o) => (string)o.GetValue(EmptyTitleProperty);

    /// <summary>Caption beside the spinner while loading.</summary>
    public static readonly DependencyProperty LoadingTextProperty =
        DependencyProperty.RegisterAttached(
            "LoadingText", typeof(string), typeof(Table), new PropertyMetadata("Loading..."));

    public static void SetLoadingText(DependencyObject o, string v) => o.SetValue(LoadingTextProperty, v);
    public static string GetLoadingText(DependencyObject o) => (string)o.GetValue(LoadingTextProperty);

    /// <summary>Error body. Section 10 requires this to state what is STILL TRUE
    /// before what is broken — "filters stay loaded in the kernel, you are still
    /// protected" — because the first thing someone reads during a failure
    /// should tell them whether they are exposed.</summary>
    public static readonly DependencyProperty ErrorTextProperty =
        DependencyProperty.RegisterAttached(
            "ErrorText", typeof(string), typeof(Table), new PropertyMetadata(""));

    public static void SetErrorText(DependencyObject o, string v) => o.SetValue(ErrorTextProperty, v);
    public static string GetErrorText(DependencyObject o) => (string)o.GetValue(ErrorTextProperty);

    /// <summary>Machine-readable code and timestamp, for a support paste. Never
    /// a raw exception - section 10 is explicit about that.</summary>
    public static readonly DependencyProperty ErrorCodeProperty =
        DependencyProperty.RegisterAttached(
            "ErrorCode", typeof(string), typeof(Table), new PropertyMetadata(""));

    public static void SetErrorCode(DependencyObject o, string v) => o.SetValue(ErrorCodeProperty, v);
    public static string GetErrorCode(DependencyObject o) => (string)o.GetValue(ErrorCodeProperty);

    // ------------------------------------------------------- sorting (0.99.246)

    /// <summary>On a GridViewColumn: the row property a click on its header sorts by -
    /// the number or time itself, not the text the cell shows. Empty: does not sort.</summary>
    public static readonly DependencyProperty SortByProperty =
        DependencyProperty.RegisterAttached(
            "SortBy", typeof(string), typeof(Table), new PropertyMetadata(""));

    public static void SetSortBy(DependencyObject o, string v) => o.SetValue(SortByProperty, v);
    public static string GetSortBy(DependencyObject o) => (string)o.GetValue(SortByProperty);

    /// <summary>On a GridViewColumn: how its table is sorted by it now, or null. Read by
    /// the header's template for the arrow; set only here.</summary>
    public static readonly DependencyProperty SortedProperty =
        DependencyProperty.RegisterAttached(
            "Sorted", typeof(ListSortDirection?), typeof(Table), new PropertyMetadata(null));

    public static void SetSorted(DependencyObject o, ListSortDirection? v) => o.SetValue(SortedProperty, v);
    public static ListSortDirection? GetSorted(DependencyObject o) => (ListSortDirection?)o.GetValue(SortedProperty);

    /// <summary>On a ListView: the column it is sorted by. Kept here because the
    /// Applications table takes columns out when it is narrow, arrow and all.</summary>
    private static readonly DependencyProperty SortedColumnProperty =
        DependencyProperty.RegisterAttached("SortedColumn", typeof(GridViewColumn), typeof(Table));

    static Table()
    {
        EventManager.RegisterClassHandler(typeof(GridViewColumnHeader), ButtonBase.ClickEvent, new RoutedEventHandler(Header_Click));
        EventManager.RegisterClassHandler(typeof(ListView), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler(List_SizeChanged));
    }

    // ------------------------------------------- fitting the window (0.99.249)

    /// <summary>On a GridViewColumn: how narrow it may become when its table is short of
    /// room. Not set: it keeps its width, as buttons, times and verdicts should.</summary>
    public static readonly DependencyProperty MinProperty =
        DependencyProperty.RegisterAttached("Min", typeof(double), typeof(Table), new PropertyMetadata(0.0));

    public static void SetMin(DependencyObject o, double v) => o.SetValue(MinProperty, v);
    public static double GetMin(DependencyObject o) => (double)o.GetValue(MinProperty);

    /// <summary>On a GridViewColumn: goes when even the narrowest widths do not fit, the lowest
    /// number first (0.99.279). Not set: it stays.</summary>
    public static readonly DependencyProperty GoesProperty =
        DependencyProperty.RegisterAttached("Goes", typeof(int), typeof(Table), new PropertyMetadata(0));

    public static void SetGoes(DependencyObject o, int v) => o.SetValue(GoesProperty, v);
    public static int GetGoes(DependencyObject o) => (int)o.GetValue(GoesProperty);

    /// <summary>The width a column has in the markup, before it was first shrunk.</summary>
    private static readonly DependencyProperty DeclaredProperty =
        DependencyProperty.RegisterAttached("Declared", typeof(double), typeof(Table), new PropertyMetadata(double.NaN));

    /// <summary>Tables do not scroll sideways, so a column past the edge cannot be reached.
    /// The columns with a Min give up room, each in proportion to what it can spare, and
    /// get it back when the window grows. A table without one is left alone.</summary>
    private static void List_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!e.WidthChanged || sender is not ListView { View: GridView grid } list || !grid.Columns.Any(c => GetMin(c) > 0)) return;
        double Declared(GridViewColumn c) => (double)c.GetValue(DeclaredProperty);
        foreach (var c in grid.Columns)
            if (double.IsNaN(Declared(c))) c.SetValue(DeclaredProperty, c.Width);

        double room = list.ActualWidth - SystemParameters.VerticalScrollBarWidth - 12;
        var shown = grid.Columns.ToList();
        foreach (var c in grid.Columns.Where(c => GetGoes(c) > 0).OrderBy(GetGoes))
        {
            bool goes = shown.Sum(x => GetMin(x) > 0 ? GetMin(x) : Declared(x)) > room;
            c.Width = goes ? 0 : Declared(c);
            if (goes) shown.Remove(c);
        }
        double over = shown.Sum(Declared) - room;
        var give = shown.Where(c => GetMin(c) > 0).ToList();
        // Above 1 at a high zoom: narrower than asked for still beats out of reach.
        double share = Math.Max(0, over / give.Sum(c => Declared(c) - GetMin(c)));
        foreach (var c in give)
            c.Width = Math.Floor(Math.Max(24, Declared(c) - (Declared(c) - GetMin(c)) * share));
    }

    /// <summary>One click sorts, the second reverses, the third gives back the table's own
    /// order. Only the view is sorted: the collection keeps its order, so a refresh still
    /// changes only the rows that differ, and an unsorted table is untouched by any of this.</summary>
    private static void Header_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not GridViewColumnHeader { Column: { } column } header || GetSortBy(column) is not { Length: > 0 } by) return;
        DependencyObject? up = header;
        while (up != null && up is not ListView) up = VisualTreeHelper.GetParent(up);
        if (up is not ListView { View: GridView grid } list) return;

        // Numbers start with the largest: the busiest program is what is looked for.
        object? row = list.Items.Count > 0 ? list.Items[0] : null;
        var first = row?.GetType().GetProperty(by)?.PropertyType is { IsPrimitive: true } t && t != typeof(bool)
            ? ListSortDirection.Descending : ListSortDirection.Ascending;
        ListSortDirection? next = GetSorted(column) is not { } now ? first
            : now == first ? (ListSortDirection)(1 - (int)first) : null;

        if (list.GetValue(SortedColumnProperty) is GridViewColumn before) SetSorted(before, null);
        SetSorted(column, next);
        list.SetValue(SortedColumnProperty, column);
        var items = list.Items;
        using (items.DeferRefresh())
        {
            items.SortDescriptions.Clear();
            items.LiveSortingProperties.Clear();
            if (next is { } direction)
            {
                items.SortDescriptions.Add(new SortDescription(by, direction));
                // Equal rows by the first column, newest first in a log; left to
                // themselves they change places at every refresh.
                string then = GetSortBy(grid.Columns[0]);
                if (then.Length > 0 && then != by)
                    items.SortDescriptions.Add(new SortDescription(then, then == "Time" ? ListSortDirection.Descending : ListSortDirection.Ascending));
                items.LiveSortingProperties.Add(by);
            }
            // Rows changed in place (the Applications list) move as their values do. Rows
            // that cannot say they changed are replaced instead, and need no watching.
            if (items.CanChangeLiveSorting) items.IsLiveSorting = next != null && row is INotifyPropertyChanged;
        }
    }
}
