using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Zerg.Core;

namespace Zerg.Views;

/// <summary>
/// A Timeline's Plot button and its menu (<see cref="TimelinePlot"/>), made
/// again each time it opens: a line per lane, its stat's list beside it
/// (grouped by how each runs over time, the unit after each name); Add a
/// lane; whose lines; the window rates and ratios are read over; Group
/// under 5% on the Damage section's; and the Timeline put back as
/// installed. A press on a stat, a whose or a window shuts the menu: each
/// counts the section again.
/// </summary>
public partial class PlotButton : UserControl
{
    public static readonly DependencyProperty PlotProperty = DependencyProperty.Register(nameof(Plot), typeof(TimelinePlot),
        typeof(PlotButton), new PropertyMetadata(null, (d, e) => ((PlotButton)d).Bind((TimelinePlot?)e.NewValue)));

    public TimelinePlot? Plot { get => (TimelinePlot?)GetValue(PlotProperty); set => SetValue(PlotProperty, value); }

    /// <summary>The path, on the button's data context, of the bool Group
    /// under 5% toggles; none on a Timeline without the switch.</summary>
    public static readonly DependencyProperty GroupPathProperty = DependencyProperty.Register(nameof(GroupPath), typeof(string),
        typeof(PlotButton), new PropertyMetadata(""));

    public string GroupPath { get => (string)GetValue(GroupPathProperty); set => SetValue(GroupPathProperty, value); }

    /// <summary>The glyph alone, at the size of a floating panel's bar tools.</summary>
    public static readonly DependencyProperty CompactProperty = DependencyProperty.Register(nameof(Compact), typeof(bool),
        typeof(PlotButton), new PropertyMetadata(false, (d, e) => ((PlotButton)d).Compacted((bool)e.NewValue)));

    public bool Compact { get => (bool)GetValue(CompactProperty); set => SetValue(CompactProperty, value); }

    /// <summary>The menu opened or shut: a panel keeps its tools showing while it is open.</summary>
    public event Action<bool>? MenuOpen;

    readonly ContextMenu menu;
    long shutAt = -1000;
    bool shutByPress;

    public PlotButton()
    {
        InitializeComponent();
        menu = (ContextMenu)Press.FindResource("Menu");
        DependencyPropertyDescriptor.FromProperty(ContextMenu.IsOpenProperty, typeof(ContextMenu)).AddValueChanged(menu, (_, _) =>
        {
            MenuOpen?.Invoke(menu.IsOpen);
            if (!menu.IsOpen) shutAt = Environment.TickCount64;
        });
        Press.PreviewMouseLeftButtonDown += (_, _) => shutByPress = Environment.TickCount64 - shutAt < 100;
    }

    void Bind(TimelinePlot? plot)
    {
        if (plot == null) return;
        if (!Compact) Words.SetBinding(TextBlock.TextProperty, new Binding(nameof(TimelinePlot.Button)) { Source = plot });
        Press.SetBinding(ToolTipProperty, new Binding(nameof(TimelinePlot.ButtonTip)) { Source = plot });
    }

    void Compacted(bool on)
    {
        if (!on) return;
        Press.SetResourceReference(StyleProperty, "BarTool");
        Press.Padding = new Thickness(0);
        Press.Margin = new Thickness(0);
        // Two lanes, a line across each.
        var glyph = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M0.5,4.5 L3.5,2 L6.5,3.5 L11.5,0.5 M0.5,10.5 L4,8 L7.5,9 L11.5,6.5"),
            StrokeThickness = 1,
            StrokeLineJoin = PenLineJoin.Round,
            Width = 12,
            Height = 11,
            SnapsToDevicePixels = true,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        glyph.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,
            new Binding(nameof(Foreground)) { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Button), 1) });
        Press.Content = glyph;
    }

    void OnPress(object sender, RoutedEventArgs e)
    {
        bool shut = shutByPress;
        shutByPress = false;
        if (menu.IsOpen)
        {
            menu.IsOpen = false;
            return;
        }
        if (shut || Plot is not { } plot) return;
        Fill(plot);
        menu.PlacementTarget = Press;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    void Fill(TimelinePlot plot)
    {
        menu.Items.Clear();
        var stats = plot.Stats;
        bool floating = plot.Floating == null && !plot.Compared;

        for (int i = 0; i < stats.Count; i++)
        {
            int lane = i;
            var head = Line((stats.Count > 1 ? (i + 1) + "  " : "") + stats[i].Title(plot.WindowShown), stats[i].Words);
            var item = new MenuItem { Header = head };
            AutomationProperties.SetName(item, "Lane " + (i + 1) + ": " + stats[i].Title(plot.WindowShown));
            Stats(item, plot, stats[i].Key, key => plot.Set(lane, key));
            if (stats.Count > 1)
            {
                item.Items.Add(new Separator());
                var remove = new MenuItem { Header = "Remove this lane" };
                remove.Click += (_, _) => Shut(() => plot.Remove(lane));
                item.Items.Add(remove);
            }
            menu.Items.Add(item);
        }
        var add = new MenuItem { Header = "Add a lane", IsEnabled = plot.CanAdd };
        AutomationProperties.SetName(add, "Add a lane");
        if (plot.CanAdd) Stats(add, plot, null, key => plot.Set(stats.Count, key));
        else add.Header = "Add a lane (" + stats.Count + " at most)";
        menu.Items.Add(add);

        if (!floating)
        {
            if (!plot.Compared)
            {
                menu.Items.Add(new Separator());
                menu.Items.Add(Heading("Lines"));
                Choice(plot.Healing ? "Per healer" : "Per character", plot.Lines == TimelinePlot.ByCharacter,
                       () => plot.Lines = TimelinePlot.ByCharacter);
                if (plot.Healing)
                    Choice("Per person healed", plot.Lines == TimelinePlot.ByTarget, () => plot.Lines = TimelinePlot.ByTarget);
                Choice("Party", plot.Lines == TimelinePlot.ByParty, () => plot.Lines = TimelinePlot.ByParty);
            }

            menu.Items.Add(new Separator());
            menu.Items.Add(Heading("Rates and ratios over"));
            foreach (var w in PlotStat.Windows)
            {
                int seconds = w;
                Choice(w == 0 ? "To date" : "The last " + w + " s", plot.Window == w, () => plot.Window = seconds);
            }

            if (GroupPath.Length > 0)
            {
                menu.Items.Add(new Separator());
                var group = new MenuItem
                {
                    Header = "Group under 5%", IsCheckable = true, DataContext = DataContext,
                    IsEnabled = plot.Lines == TimelinePlot.ByCharacter,
                };
                group.SetBinding(MenuItem.IsCheckedProperty, new Binding(GroupPath) { Mode = BindingMode.TwoWay });
                group.SetBinding(ToolTipProperty, new Binding(nameof(MainViewModel.GroupTip)));
                menu.Items.Add(group);
            }
        }

        menu.Items.Add(new Separator());
        var restore = new MenuItem
        {
            Header = floating ? "Follow the main window's Timeline" : "Reset Timeline",
            IsEnabled = !plot.IsInstalled,
        };
        restore.Click += (_, _) => Shut(plot.Restore);
        menu.Items.Add(restore);
    }

    /// <summary>A stat's list under <paramref name="item"/>, by group, the one
    /// <paramref name="ticked"/> ticked; a press plots it.</summary>
    void Stats(MenuItem item, TimelinePlot plot, string? ticked, Action<string> pick)
    {
        string? group = null;
        foreach (var stat in plot.Choices)
        {
            if (stat.Group != group)
            {
                if (group != null) item.Items.Add(new Separator());
                item.Items.Add(Heading(stat.Group));
                group = stat.Group;
            }
            var key = stat.Key;
            var line = new MenuItem
            {
                Header = Line(stat.Name + (stat.Estimate ? " (estimate)" : ""), stat.Words),
                IsChecked = key == ticked,
            };
            AutomationProperties.SetName(line, stat.Name);
            line.Click += (_, _) => Shut(() => pick(key));
            item.Items.Add(line);
        }
    }

    void Choice(string words, bool on, Action pick)
    {
        var item = new MenuItem { Header = words, IsChecked = on };
        item.Click += (_, _) => Shut(pick);
        menu.Items.Add(item);
    }

    /// <summary>The menu shut, then the change: it counts the section again.</summary>
    void Shut(Action change)
    {
        menu.IsOpen = false;
        change();
    }

    /// <summary>A group's name over its lines: not a line itself.</summary>
    static MenuItem Heading(string words)
    {
        var text = new TextBlock { Text = words.ToUpperInvariant(), FontSize = 10, FontWeight = FontWeights.SemiBold };
        text.SetResourceReference(TextBlock.ForegroundProperty, "Text3Brush");
        return new MenuItem { Header = text, IsHitTestVisible = false, Focusable = false, Height = 22 };
    }

    /// <summary>A name, and after it in the quietest ink a note (its unit).</summary>
    static DockPanel Line(string name, string note)
    {
        var words = new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var unit = new TextBlock { Text = note, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 11 };
        unit.SetResourceReference(TextBlock.ForegroundProperty, "Text3Brush");
        var line = new DockPanel { MinWidth = 170 };
        DockPanel.SetDock(unit, Dock.Right);
        line.Children.Add(unit);
        line.Children.Add(words);
        return line;
    }
}
