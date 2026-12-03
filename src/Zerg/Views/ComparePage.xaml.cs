using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Zerg.Views;

/// <summary>
/// The Compare page: while a side of Compare is empty, the two sides, the
/// runs to fill them and a place to drop or browse for another, on an
/// <see cref="EmptyPage"/>. A side's slot takes a dropped file and renames
/// in place as the runs band's chips do (<see cref="CompareSection"/>). Its
/// data context is the <see cref="MainViewModel"/>.
/// </summary>
public partial class ComparePage : UserControl
{
    public ComparePage() => InitializeComponent();

    /// <summary>A file over a slot lights the slot, not the page's outline:
    /// it goes into that side, not the next empty one.</summary>
    void OnSlotDrag(object sender, DragEventArgs e)
    {
        CompareSection.SlotDrag(sender, e);
        if (DataContext is MainViewModel model) model.ViewOver = false;
    }

    void OnSlotLeave(object sender, DragEventArgs e) => CompareSection.SlotLeave(sender);

    void OnSlotDrop(object sender, DragEventArgs e)
    {
        CompareSection.SlotDrop(sender, e);
        if (DataContext is MainViewModel model) model.ViewOver = false;
    }

    void OnNameShown(object sender, DependencyPropertyChangedEventArgs e) => CompareSection.NameShown(sender, e);
    void OnNameKey(object sender, KeyEventArgs e) => CompareSection.NameKey(sender, e);
    void OnNameLeft(object sender, KeyboardFocusChangedEventArgs e) => CompareSection.NameLeft(sender);
}
