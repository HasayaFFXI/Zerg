using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Zerg.Views;

/// <summary>
/// The Compare section's bands: the runs band (each side's chip, which opens
/// its picker and is renamed in place) and the band of eight figures, once
/// both sides hold a run (until then the <see cref="ComparePage"/> is on
/// screen). The panes under them are
/// <see cref="ComparePanes"/>. Its data context is the
/// <see cref="CompareViewModel"/>.
///
/// <para>It is one of the things that stand above a section's panes in the
/// main window's page (<see cref="PageStack"/>), so it is as tall as it asks
/// to be and the panes have what is left.</para>
/// </summary>
public partial class CompareSection : UserControl
{
    public static readonly DependencyProperty BandColumnsProperty =
        DependencyProperty.Register(nameof(BandColumns), typeof(int), typeof(CompareSection), new PropertyMetadata(8));

    public CompareSection()
    {
        InitializeComponent();
        SizeChanged += (_, e) => BandColumns = e.NewSize.Width >= 700 ? 8 : 2;
    }

    /// <summary>The band's figures across: eight, or two in a narrow window.</summary>
    public int BandColumns { get => (int)GetValue(BandColumnsProperty); set => SetValue(BandColumnsProperty, value); }

    // ------------------------------------------------------ dropping a file

    static RunSide? SideOf(object sender) => (sender as FrameworkElement)?.DataContext as RunSide;

    internal static string? FileIn(DragEventArgs e) =>
        e.Data.GetDataPresent(DataFormats.FileDrop) && e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files
            ? files[0] : null;

    /// <summary>Only a file can be dropped on a chip (or on the Compare
    /// page's slot, <see cref="ComparePage"/>); anything else is turned away.</summary>
    void OnSlotDrag(object sender, DragEventArgs e) => SlotDrag(sender, e);
    void OnSlotLeave(object sender, DragEventArgs e) => SlotLeave(sender);
    void OnSlotDrop(object sender, DragEventArgs e) => SlotDrop(sender, e);

    internal static void SlotDrag(object sender, DragEventArgs e)
    {
        bool file = FileIn(e) != null;
        e.Effects = file ? DragDropEffects.Copy : DragDropEffects.None;
        if (SideOf(sender) is { } side) side.IsOver = file;
        e.Handled = true;
    }

    internal static void SlotLeave(object sender)
    {
        if (SideOf(sender) is { } side) side.IsOver = false;
    }

    internal static void SlotDrop(object sender, DragEventArgs e)
    {
        if (SideOf(sender) is not { } side) return;
        side.IsOver = false;
        if (FileIn(e) is { } path) side.Take(path);
        e.Handled = true;
    }

    // ------------------------------------------------------ renaming in place

    void OnNameShown(object sender, DependencyPropertyChangedEventArgs e) => NameShown(sender, e);
    void OnNameKey(object sender, KeyEventArgs e) => NameKey(sender, e);
    void OnNameLeft(object sender, KeyboardFocusChangedEventArgs e) => NameLeft(sender);

    /// <summary>The name's field, shown: focused, the name selected.</summary>
    internal static void NameShown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox box || !(bool)e.NewValue) return;
        box.Dispatcher.BeginInvoke(() =>
        {
            box.Focus();
            box.SelectAll();
        });
    }

    /// <summary>Enter or Esc keeps the name typed and shuts the field.</summary>
    internal static void NameKey(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape) || SideOf(sender) is not { } side) return;
        side.DoneCommand.Execute(null);
        e.Handled = true;
    }

    internal static void NameLeft(object sender)
    {
        if (SideOf(sender) is { Renaming: true } side) side.DoneCommand.Execute(null);
    }

    // ------------------------------------------------------------ the picker

    /// <summary>The picker opens on its first line that can be taken. Its
    /// lines are made as it opens, and laid out after: the focus waits for them.</summary>
    void OnPickerOpened(object? sender, EventArgs e)
    {
        if (sender is not Popup { Child: FrameworkElement child }) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (Find<Button>(child, b => b.IsEnabled && b.Focusable) is { } first) first.Focus();
        });
    }

    static T? Find<T>(DependencyObject root, Func<T, bool> fits) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T t && fits(t)) return t;
            if (Find(child, fits) is { } deeper) return deeper;
        }
        return null;
    }

    /// <summary>Esc shuts the picker, the keyboard back on the chip.</summary>
    void OnPickerKey(object sender, KeyEventArgs e)
    {
        if (SideOf(sender) is not { } side || e.Key != Key.Escape) return;
        side.Picking = false;
        e.Handled = true;
    }
}
