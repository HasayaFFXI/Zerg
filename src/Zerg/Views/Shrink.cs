using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Zerg.Views;

/// <summary>
/// Holds a line of text that would rather be smaller than cut short: a
/// name in the band (Top DPS, Top healer), which is the point of its cell.
/// The text is set at its own size if it fits the room it is given, else a
/// step smaller, else a step smaller again, and only then cut with an
/// ellipsis (the text's own trimming). The steps are fractions of the size
/// its style gives it, so it follows the type ramp.
/// </summary>
public sealed class Shrink : Decorator
{
    /// <summary>The sizes tried, as fractions of the text's own: 22 units
    /// down to 18, then 15.</summary>
    static readonly double[] Steps = [1, 0.82, 0.68];

    double basis = double.NaN;
    TextBlock? watched;

    static readonly DependencyPropertyDescriptor TextChanged =
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));

    protected override Size MeasureOverride(Size available)
    {
        if (Child is not TextBlock text) return base.MeasureOverride(available);
        if (!ReferenceEquals(text, watched))
        {
            // A new name may be no wider than the room, as the old one was,
            // and so not move the text's own size: ask again whenever it changes.
            if (watched != null) TextChanged.RemoveValueChanged(watched, OnText);
            TextChanged.AddValueChanged(text, OnText);
            watched = text;
            text.ClearValue(TextBlock.FontSizeProperty);
            basis = text.FontSize;
        }

        double size = basis;
        if (!double.IsInfinity(available.Width) && !string.IsNullOrEmpty(text.Text))
        {
            var face = new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch);
            double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            foreach (double step in Steps)
            {
                size = Math.Round(basis * step * 2) / 2;
                var drawn = new FormattedText(text.Text, CultureInfo.CurrentUICulture, text.FlowDirection, face, size,
                                              Brushes.Black, dip);
                if (drawn.WidthIncludingTrailingWhitespace + text.Padding.Left + text.Padding.Right <= available.Width)
                    break;
            }
        }
        if (text.FontSize != size) text.FontSize = size;
        text.Measure(available);
        return text.DesiredSize;
    }

    void OnText(object? sender, EventArgs e) => InvalidateMeasure();
}
