using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Zerg.Views;

/// <summary>
/// An empty page's drop strip: what can be dropped (<see cref="Text"/>),
/// and Browse… (<see cref="Command"/>), named to UI Automation by
/// <see cref="Called"/>.
/// </summary>
public partial class DropStrip : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(DropStrip), new PropertyMetadata(""));
    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(DropStrip));
    public static readonly DependencyProperty TipProperty =
        DependencyProperty.Register(nameof(Tip), typeof(string), typeof(DropStrip), new PropertyMetadata(""));
    public static readonly DependencyProperty CalledProperty =
        DependencyProperty.Register(nameof(Called), typeof(string), typeof(DropStrip), new PropertyMetadata(""));

    public DropStrip() => InitializeComponent();

    /// <summary>"Drop a parse (.zerg) anywhere, or".</summary>
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    /// <summary>Browse…'s tooltip.</summary>
    public string Tip { get => (string)GetValue(TipProperty); set => SetValue(TipProperty, value); }
    /// <summary>Browse…'s name to UI Automation.</summary>
    public string Called { get => (string)GetValue(CalledProperty); set => SetValue(CalledProperty, value); }
}
