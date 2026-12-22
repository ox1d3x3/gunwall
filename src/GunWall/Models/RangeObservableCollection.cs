using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace GunWall.Models;

/// <summary>
/// An ObservableCollection that can replace its whole contents with ONE change
/// notification.
///
/// Refilling with Clear() followed by a loop of Add() raises a notification per
/// row, and a bound list does work for each. The traffic breakdown was refilled
/// that way on every connection snapshot - fifty-two notifications per refresh for
/// fifty rows - and the services list with one per Windows service, a few hundred.
///
/// ReplaceAll raises a single Reset. That is exactly what Clear() raised before
/// the first Add, so a bound list ends in the same state it reached before: same
/// items, same order, selection cleared, scroll position handled as it was after
/// Clear.
/// </summary>
public sealed class RangeObservableCollection<T> : ObservableCollection<T>
{
    public void ReplaceAll(IEnumerable<T> items)
    {
        // Materialised first: if the source is lazy and throws part-way, the
        // collection is left as it was rather than half-replaced.
        var incoming = new List<T>(items);

        CheckReentrancy();
        Items.Clear();
        foreach (T item in incoming) Items.Add(item);

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(
            NotifyCollectionChangedAction.Reset));
    }

    /// <summary>
    /// Brings the contents to <paramref name="items"/> row by row (0.99.245.2): a row
    /// equal to the one already at its index raises nothing, a different one is
    /// replaced in place, and rows are added or removed only at the end.
    ///
    /// For lists refreshed every second while on screen. A Reset - or a new
    /// ItemsSource - makes the bound list recreate every row, and on the Traffic page
    /// that rebuild and its layout held the window's thread for 166 ms on average
    /// once a second, which paused the Traffic map. Rows are records, so equality is
    /// by value.
    /// </summary>
    public void SyncTo(IReadOnlyList<T> items)
    {
        var same = EqualityComparer<T>.Default;
        int common = Math.Min(Count, items.Count);
        for (int i = 0; i < common; i++)
            if (!same.Equals(this[i], items[i])) this[i] = items[i];
        while (Count > items.Count) this.RemoveAt(Count - 1);
        for (int i = Count; i < items.Count; i++) Add(items[i]);
    }
}
