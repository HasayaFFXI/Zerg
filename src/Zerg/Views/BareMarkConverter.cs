using System.Globalization;
using System.Windows.Data;

namespace Zerg.Views;

/// <summary>
/// True while a band's spark has nothing to draw: fewer than two points,
/// or none above nothing. A single bar or a flat line under its caption
/// looks broken, so the mark and its caption stand aside until there is a
/// shape to show. Anything that is not a list of figures (a share bar's
/// slices, or no list at all) is never bare: its own triggers decide.
/// </summary>
public sealed class BareMarkConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is IReadOnlyList<double> points && (points.Count < 2 || !points.Any(p => p > 0));

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
