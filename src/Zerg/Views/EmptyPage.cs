using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Zerg.Views;

/// <summary>
/// A page with nothing open on it yet, the View page's, the Replay page's
/// and the Compare page's: a mark, a title and a line saying what the page is for, then what
/// it holds (its content), in one column in the middle of the page and a
/// little above halfway down; on a window too short for it, the page
/// scrolls. The whole page takes a dropped file. Drawn by the style
/// <c>EmptyPage</c> in App.xaml, which it names itself (a class of Zerg's own
/// finds no style by its type). Its data context is the
/// <see cref="MainViewModel"/>.
/// </summary>
public class EmptyPage : ContentControl
{
    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(EmptyPage), new PropertyMetadata(""));
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(EmptyPage), new PropertyMetadata(""));
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(EmptyPage), new PropertyMetadata(""));

    /// <summary>The page's mark, a glyph of the icon font, on its tile.</summary>
    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    /// <summary>What the page is for, under the title.</summary>
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

    /// <summary>A file dropped here is replayed (the Replay page); otherwise
    /// it is opened as the View page opens one.</summary>
    public bool Replays { get; set; }

    /// <summary>A file dropped here goes into the next empty side of
    /// Compare (the Compare page).</summary>
    public bool Compares { get; set; }

    public EmptyPage()
    {
        SetResourceReference(StyleProperty, "EmptyPage");
        AllowDrop = true;
        DragEnter += OnDrag;
        DragOver += OnDrag;
        DragLeave += (_, _) =>
        {
            if (Model is { } model) model.ViewOver = false;
        };
        Drop += OnDrop;
    }

    MainViewModel? Model => DataContext as MainViewModel;

    /// <summary>The title and the line are in the template, where UI
    /// Automation does not see text: the page is a group named by its title,
    /// the line its help text.</summary>
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    sealed class Peer(EmptyPage page) : FrameworkElementAutomationPeer(page)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
        protected override string GetClassNameCore() => nameof(EmptyPage);
        protected override string GetNameCore() => page.Title;
        protected override string GetHelpTextCore() => page.Text;
    }

    /// <summary>Only a file can be dropped on the page; anything else is turned away.</summary>
    void OnDrag(object sender, DragEventArgs e)
    {
        bool file = CompareSection.FileIn(e) != null;
        e.Effects = file ? DragDropEffects.Copy : DragDropEffects.None;
        if (Model is { } model) model.ViewOver = file;
        e.Handled = true;
    }

    void OnDrop(object sender, DragEventArgs e)
    {
        if (Model is not { } model) return;
        model.ViewOver = false;
        if (CompareSection.FileIn(e) is { } path)
        {
            if (Compares) model.Compare.TakeFile(path);
            else if (Replays) model.TakeReplay(path);
            else model.Take(path);
        }
        e.Handled = true;
    }
}
