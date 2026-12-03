using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Zerg.Core;
using Zerg.Core.Charts;

namespace Zerg.Charts;

/// <summary>A range dragged across a Timeline (<see cref="RangeChart.PickCommand"/>):
/// settled once let go, before that where the drag has got to.</summary>
public sealed record RangePick(ClockRange Range, bool Settled);

/// <summary>
/// A chart over time that a range is picked on by dragging across it: the
/// Timelines (<see cref="LineChart"/>) and Compare's Gap view
/// (<see cref="GapChart"/>).
///
/// <para>While <see cref="PickCommand"/> is set, a drag over the plot hands
/// it the stretch dragged (<see cref="ClockRange"/>), and <see cref="Picked"/>
/// is drawn lit in the accent with the rest dimmed. An edge of the range is
/// taken by pressing on it and moves alone, the other where it was; the
/// range is carried by its middle, as long as it was, as a replay's range
/// is; a click outside the range, not a drag, lets it go
/// (<see cref="ResetCommand"/>). The range has a layer of its own
/// (<see cref="RangeLayer"/>), placed by the time axis; while a drag is
/// under way it is drawn from the drag alone, and handed on as it goes
/// (<see cref="RangePick"/>, not settled), so what it cuts can be counted as
/// it moves. Let go, it is handed on settled; called off (Esc, the capture
/// lost), the range picked before it is handed back.</para>
///
/// <para><b>The chart zooms into the range picked</b> (<see cref="ViewOf"/>,
/// <see cref="Zoom.View"/>): the range and a tenth of its length either
/// side, to be clicked to let it go. The view stands while a drag is under
/// way, so the clock under the pointer never moves, and follows the range
/// once it is let go. A chart that cannot be dragged across (a floating
/// panel's) zooms with the range it is shown.</para>
/// </summary>
public abstract class RangeChart : Chart
{
    public static readonly DependencyProperty PickedProperty = DependencyProperty.Register(nameof(Picked), typeof(ClockRange),
        typeof(RangeChart), new FrameworkPropertyMetadata(null, (d, _) => ((RangeChart)d).OnPickedChanged()));

    public static readonly DependencyProperty PickCommandProperty = DependencyProperty.Register(nameof(PickCommand),
        typeof(ICommand), typeof(RangeChart), new PropertyMetadata(null));

    public static readonly DependencyProperty ResetCommandProperty = DependencyProperty.Register(nameof(ResetCommand),
        typeof(ICommand), typeof(RangeChart), new PropertyMetadata(null));

    public static readonly DependencyProperty AccentProperty = RegisterInk(nameof(Accent), typeof(RangeChart));

    /// <summary>How strong the dimming outside a range is; the light inside it;
    /// a range's edges.</summary>
    const double OutsideStrength = 0.6, InsideStrength = 0.08, RangeEdge = 1.5;
    /// <summary>How far the pointer must go before a press is a drag, not a click.</summary>
    const double DragSlop = 4;
    /// <summary>How near an edge of the range the pointer must be to take it.</summary>
    const double Reach = 7;

    /// <summary>Where the range is drawn: over the chart's lines, under what
    /// stands at their ends. The chart puts it among its layers.</summary>
    protected readonly DrawingVisual RangeLayer = new();

    /// <summary>What a press took hold of: a new range from where it was
    /// pressed, an edge of the range, or the range by its middle.</summary>
    enum Grip { New, Edge, Middle }

    /// <summary>A drag under way: what it holds, where it was pressed, on
    /// the clock and across the chart, and where it has got to. An edge taken
    /// is dragged from the other, which stays: At is that edge, To the one in
    /// hand. Live once it has gone far enough to be a drag, not a click, and
    /// so handed on as it goes; Before, the range picked when it began.</summary>
    (Grip Hold, double At, double X, double To, bool Live, ClockRange? Before)? dragging;

    protected RangeChart()
    {
        SetResourceReference(AccentProperty, "AccentBrush");
    }

    /// <summary>The range picked, on the chart's clock: lit, and the rest
    /// of the plot dimmed. Null: none.</summary>
    public ClockRange? Picked { get => (ClockRange?)GetValue(PickedProperty); set => SetValue(PickedProperty, value); }

    /// <summary>The range handed back while this chart's own drag is under
    /// way changes nothing but the range layer, which the drag draws: the
    /// view stands until it is let go (and the release redraws). Otherwise
    /// the view follows the range, so the chart is drawn again.</summary>
    void OnPickedChanged()
    {
        if (dragging != null) DrawRange();
        else InvalidateVisual();
    }

    /// <summary>Given the stretch dragged across the plot, a <see cref="RangePick"/>,
    /// as the drag goes and once more when it is let go.
    /// Null: the chart cannot be dragged across (a floating panel's).</summary>
    public ICommand? PickCommand { get => (ICommand?)GetValue(PickCommandProperty); set => SetValue(PickCommandProperty, value); }

    /// <summary>A click outside the range: let it go.</summary>
    public ICommand? ResetCommand { get => (ICommand?)GetValue(ResetCommandProperty); set => SetValue(ResetCommandProperty, value); }

    /// <summary>A range's edges, and the light inside it.</summary>
    public Brush Accent { get => Get(AccentProperty); set => SetValue(AccentProperty, value); }

    /// <summary>The plot as last drawn and the stretch of the clock it spans,
    /// its left edge to its right; null while there is nothing drawn to pick
    /// a range on.</summary>
    protected readonly record struct PickSpan(Box Plot, double T0, double T1)
    {
        public double Px(double t) => Plot.X + (t - T0) / (T1 - T0) * Plot.W;
    }

    /// <summary>The span a range is picked over, as the chart last drew it.</summary>
    protected abstract PickSpan? Span { get; }

    /// <summary>How far under the plot a press still starts a range (the time axis's ticks).</summary>
    protected virtual double Below => 0;

    /// <summary>The view last shown: kept while a drag is under way.</summary>
    ClockRange? shown;

    /// <summary>
    /// The stretch of the clock to show across the plot, for a chart whose
    /// data spans <paramref name="t0"/> to <paramref name="t1"/>: zoomed into
    /// the range picked, with its margin (<see cref="Zoom.View"/>), or null
    /// for the whole span. While a drag is under way, the view it began in.
    /// </summary>
    protected ClockRange? ViewOf(double t0, double t1)
    {
        if (dragging == null) shown = Zoom.View(Picked, t0, t1);
        return shown;
    }

    // ------------------------------------------------------------- the range

    /// <summary>The range over the plot: the drag under way, or the range
    /// picked. Outside it the plot is dimmed in the chart's surface; inside,
    /// a faint light in the accent between two accent rules. Placed by the
    /// time axis, so a chart draws it whenever its time axis moves.</summary>
    protected void DrawRange()
    {
        using var dc = RangeLayer.RenderOpen();
        if (Span is not { } l) return;
        var (from, to) = dragging is { } d && Dragged(l, d) is { } r ? (r.From, r.To)
                       : Picked is { } p ? (p.From, p.To) : (double.NaN, double.NaN);
        if (double.IsNaN(from)) return;
        var plot = l.Plot;
        double x0 = Math.Clamp(SnapLine(l.Px(from)), plot.X, plot.Right);
        double x1 = Math.Clamp(SnapLine(l.Px(to)), plot.X, plot.Right);
        var outside = Faint(Surface, OutsideStrength, 12);
        if (x0 > plot.X) dc.DrawRectangle(outside, null, new Rect(plot.X, plot.Y, x0 - plot.X, plot.H));
        if (x1 < plot.Right) dc.DrawRectangle(outside, null, new Rect(x1, plot.Y, plot.Right - x1, plot.H));
        if (x1 > x0) dc.DrawRectangle(Faint(Accent, InsideStrength, 13), null, new Rect(x0, plot.Y, x1 - x0, plot.H));
        var rule = CachedPen(Accent, 14, () => new Pen(Accent, RangeEdge));
        dc.DrawLine(rule, new Point(x0, plot.Y), new Point(x0, plot.Bottom));
        dc.DrawLine(rule, new Point(x1, plot.Y), new Point(x1, plot.Bottom));
    }

    /// <summary>A brush at a strength, kept with the pens (its kind a pen
    /// kind no pen uses), so a theme change makes it again.</summary>
    Brush Faint(Brush ink, double strength, int kind) => CachedPen(ink, kind, () =>
    {
        var faint = ink.Clone();
        faint.Opacity *= strength;
        faint.Freeze();
        return new Pen(faint, 0);
    }).Brush;

    /// <summary>A time on the chart's clock at a point across the plot,
    /// inside its span, to the tenth of a second.</summary>
    static double TimeAt(PickSpan l, double x)
    {
        double t = l.T0 + (x - l.Plot.X) / l.Plot.W * (l.T1 - l.T0);
        return Math.Clamp(Math.Round(t / 100) * 100, l.T0, l.T1);
    }

    /// <summary>The range a drag has made so far: from where it was pressed
    /// to where it is, or, carried by its middle, the range it began with
    /// moved as far as the pointer has, never past either end of the plot.</summary>
    static ClockRange? Dragged(PickSpan l, (Grip Hold, double At, double X, double To, bool Live, ClockRange? Before) d)
    {
        if (d.Hold != Grip.Middle || d.Before is not { } b) return ClockRange.Of(d.At, d.To);
        double from = Math.Clamp(b.From + d.To - d.At, l.T0, Math.Max(l.T0, l.T1 - b.Length));
        return new ClockRange(from, from + b.Length);
    }

    /// <summary>The range picked, carried by its middle at a point across the
    /// plot: inside it, clear of its edges, and short of the whole plot,
    /// which has nowhere to be carried (a press there starts a new range).</summary>
    bool MiddleAt(PickSpan l, double x) =>
        Picked is { } p && x > l.Px(p.From) && x < l.Px(p.To) && (p.From > l.T0 || p.To < l.T1);

    /// <summary>The edge of the range picked within reach of a point across
    /// the plot, the nearer if both are: the edge in hand, and the other.</summary>
    (double Held, double Other)? EdgeAt(PickSpan l, double x)
    {
        if (Picked is not { } p) return null;
        double from = Math.Abs(l.Px(p.From) - x), to = Math.Abs(l.Px(p.To) - x);
        if (Math.Min(from, to) > Reach) return null;
        return to <= from ? (p.To, p.From) : (p.From, p.To);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (PickCommand == null || Span is not { } l) return;
        var p = e.GetPosition(this);
        var plot = l.Plot;
        if (p.X < plot.X || p.X > plot.Right || p.Y < plot.Y || p.Y > plot.Bottom + Below) return;
        double at = TimeAt(l, p.X);
        // Marked before the capture: capturing raises a move before it returns.
        dragging = EdgeAt(l, p.X) is { } edge ? (Grip.Edge, edge.Other, p.X, edge.Held, false, Picked)
                 : MiddleAt(l, p.X) ? (Grip.Middle, at, p.X, at, false, Picked)
                 : (Grip.New, at, p.X, at, false, Picked);
        HoverAt(null);
        if (!CaptureMouse())
        {
            dragging = null;
            return;
        }
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragging is not { } d || Span is not { } l)
        {
            // The pointer says what a press would take: an edge, or the range.
            double px = e.GetPosition(this).X;
            var cursor = PickCommand == null || Span is not { } at ? Cursors.Cross
                       : EdgeAt(at, px) != null ? Cursors.SizeWE
                       : MiddleAt(at, px) ? Cursors.SizeAll : Cursors.Cross;
            if (Cursor != cursor) Cursor = cursor;
            base.OnMouseMove(e);
            return;
        }
        double x = e.GetPosition(this).X;
        var to = TimeAt(l, x);
        bool live = d.Live || Math.Abs(x - d.X) >= DragSlop;
        if (to == d.To && live == d.Live) return;
        dragging = d = d with { To = to, Live = live };
        DrawRange();
        // Handed on as it goes: the section counts it while it moves.
        if (live && Dragged(l, d) is { Length: > 0 } picked) Pick(picked, settled: false);
    }

    void Pick(ClockRange range, bool settled)
    {
        var pick = new RangePick(range, settled);
        if (PickCommand is { } command && command.CanExecute(pick)) command.Execute(pick);
    }

    void Reset()
    {
        if (ResetCommand is { } reset && reset.CanExecute(null)) reset.Execute(null);
    }

    /// <summary>A drag called off: the range it began with, back.</summary>
    void PutBack(ClockRange? before)
    {
        if (before is { } b) Pick(b, settled: true);
        else Reset();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (dragging is not { } d) return;
        dragging = null;
        // Let go of the capture after the drag is over, so losing it does
        // not call the drag off.
        ReleaseMouseCapture();
        e.Handled = true;
        double x = e.GetPosition(this).X;
        var picked = Span is { } held ? Dragged(held, d) : ClockRange.Of(d.At, d.To);
        bool moved = d.Live || Math.Abs(x - d.X) >= DragSlop;
        if (moved && picked is { Length: > 0 }) Pick(picked, settled: true);
        // Dragged back onto itself: nothing picked, the range as it was.
        else if (moved) PutBack(d.Before);
        // A click outside the range lets it go; inside it, or on an edge,
        // it leaves the range as it was.
        else if (d.Hold == Grip.New && Picked is { } p && !p.Holds(d.At)) Reset();
        DrawRange();
        HoverAt(e.GetPosition(this));
        // The drag is over: the view follows the range it left (which may
        // be the range it handed on as it went, and so no change of Picked).
        InvalidateVisual();
    }

    /// <summary>The capture taken away mid-drag (another window, Esc): the
    /// drag is called off, and the range is as it was before it.</summary>
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (dragging is not { } d) return;
        dragging = null;
        if (d.Live) PutBack(d.Before);
        DrawRange();
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape && dragging != null) ReleaseMouseCapture();
    }
}
