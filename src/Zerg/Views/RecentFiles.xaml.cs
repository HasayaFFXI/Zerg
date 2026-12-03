using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Zerg.Views;

/// <summary>
/// A card of recent files, a line each (<see cref="RecentFile"/>): the View
/// page's parses, the Replay page's event files and the Compare page's
/// runs, drawn alike. A press runs <see cref="Command"/> with the line. With a
/// <see cref="RemoveCommand"/>, a line's menu has "Remove from list", and
/// Delete on the line the keyboard is on does the same, the keyboard then
/// on the line that took its place.
/// </summary>
public partial class RecentFiles : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(RecentFiles), new PropertyMetadata(""));
    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(RecentFiles), new PropertyMetadata(""));
    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(IEnumerable), typeof(RecentFiles),
                                    new PropertyMetadata(null, (d, _) => ((RecentFiles)d).Counted()));
    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(RecentFiles));
    public static readonly DependencyProperty RemoveCommandProperty =
        DependencyProperty.Register(nameof(RemoveCommand), typeof(ICommand), typeof(RecentFiles),
                                    new PropertyMetadata(null, (d, e) => d.SetValue(RemovesKey, e.NewValue != null)));
    public static readonly DependencyProperty EmptyProperty =
        DependencyProperty.Register(nameof(Empty), typeof(string), typeof(RecentFiles), new PropertyMetadata(""));
    public static readonly DependencyProperty ParsesProperty =
        DependencyProperty.Register(nameof(Parses), typeof(bool), typeof(RecentFiles), new PropertyMetadata(false));
    public static readonly DependencyProperty RunHeadingProperty =
        DependencyProperty.Register(nameof(RunHeading), typeof(string), typeof(RecentFiles), new PropertyMetadata("Parse"));
    public static readonly DependencyProperty SlotsProperty =
        DependencyProperty.Register(nameof(Slots), typeof(bool), typeof(RecentFiles), new PropertyMetadata(false));
    public static readonly DependencyProperty CommandAProperty =
        DependencyProperty.Register(nameof(CommandA), typeof(ICommand), typeof(RecentFiles));
    public static readonly DependencyProperty CommandBProperty =
        DependencyProperty.Register(nameof(CommandB), typeof(ICommand), typeof(RecentFiles));

    static readonly DependencyPropertyKey RemovesKey =
        DependencyProperty.RegisterReadOnly(nameof(Removes), typeof(bool), typeof(RecentFiles), new PropertyMetadata(false));
    public static readonly DependencyProperty RemovesProperty = RemovesKey.DependencyProperty;
    static readonly DependencyPropertyKey HasLinesKey =
        DependencyProperty.RegisterReadOnly(nameof(HasLines), typeof(bool), typeof(RecentFiles), new PropertyMetadata(false));
    public static readonly DependencyProperty HasLinesProperty = HasLinesKey.DependencyProperty;

    public RecentFiles() => InitializeComponent();

    /// <summary>The card's title, over its headings: "Recent parses".</summary>
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    /// <summary>The mark on the line under the pointer, the page's own glyph.</summary>
    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    /// <summary>The lines, <see cref="RecentFile"/>s.</summary>
    public IEnumerable? Items { get => (IEnumerable?)GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    /// <summary>What a press on a line runs, given its path.</summary>
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    /// <summary>What takes a line off the list, given the line; none, and
    /// lines are not taken off.</summary>
    public ICommand? RemoveCommand { get => (ICommand?)GetValue(RemoveCommandProperty); set => SetValue(RemoveCommandProperty, value); }
    /// <summary>What the card says with no lines; empty to say nothing (as
    /// while the list is still being read).</summary>
    public string Empty { get => (string)GetValue(EmptyProperty); set => SetValue(EmptyProperty, value); }
    /// <summary>A list of parses or runs: the Parse column is drawn.</summary>
    public bool Parses { get => (bool)GetValue(ParsesProperty); set => SetValue(ParsesProperty, value); }
    /// <summary>That column's heading: "Parse", or "Run" in Compare's list.</summary>
    public string RunHeading { get => (string)GetValue(RunHeadingProperty); set => SetValue(RunHeadingProperty, value); }
    /// <summary>A list of runs for Compare's two sides: an A and a B button
    /// on each line in the Size column's place (<see cref="CommandA"/>,
    /// <see cref="CommandB"/>, given the line).</summary>
    public bool Slots { get => (bool)GetValue(SlotsProperty); set => SetValue(SlotsProperty, value); }
    public ICommand? CommandA { get => (ICommand?)GetValue(CommandAProperty); set => SetValue(CommandAProperty, value); }
    public ICommand? CommandB { get => (ICommand?)GetValue(CommandBProperty); set => SetValue(CommandBProperty, value); }

    /// <summary>Lines can be taken off the list.</summary>
    public bool Removes => (bool)GetValue(RemovesProperty);
    /// <summary>There are lines: the headings are drawn over them.</summary>
    public bool HasLines => (bool)GetValue(HasLinesProperty);

    void Counted() => SetValue(HasLinesKey, Items?.Cast<object>().Any() == true);

    void OnRemove(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: RecentFile line }) Remove(line);
    }

    void OnLineKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete || Keyboard.Modifiers != ModifierKeys.None || !Removes) return;
        if (sender is FrameworkElement { DataContext: RecentFile line })
        {
            Remove(line);
            e.Handled = true;
        }
    }

    /// <summary>Takes a line off; the keyboard, if it was on it, goes to the
    /// line now where it stood, or the last.</summary>
    void Remove(RecentFile line)
    {
        if (RemoveCommand is not { } remove || !remove.CanExecute(line)) return;
        int at = Items?.Cast<object>().ToList().IndexOf(line) ?? -1;
        bool keyed = List.IsKeyboardFocusWithin;
        remove.Execute(line);
        if (!keyed || at < 0) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            int count = List.Items.Count;
            if (count == 0) return;
            if (List.ItemContainerGenerator.ContainerFromIndex(Math.Min(at, count - 1)) is ContentPresenter holder
                && holder.ContentTemplate?.FindName("Line", holder) is Button next)
            {
                next.Focus();
            }
        });
    }
}
