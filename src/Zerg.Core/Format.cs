using System.Globalization;

namespace Zerg.Core;

/// <summary>
/// How Zerg spells its numbers and times. US-style grouping (1,234,567)
/// whatever the machine's culture, so a figure reads the same on every
/// player's screen and in every screenshot.
///
/// <para><b>One rounding rule</b>: a figure is rounded on its value, halves
/// away from zero, to the places it is printed with. A figure that rounds to
/// zero is printed without a sign. Not a number is a dash, as an empty cell
/// is.</para>
/// </summary>
public static class Format
{
    static readonly CultureInfo Us = CultureInfo.InvariantCulture;

    /// <summary>Rounded and grouped: 1,234,568.</summary>
    public static string Int(double n) => Num(n, 0);

    /// <summary>Grouped, with exactly <paramref name="dp"/> decimals: 1,234.6.</summary>
    public static string Num(double n, int dp = 1)
    {
        if (double.IsNaN(n)) return "—";
        if (double.IsInfinity(n)) return n > 0 ? "∞" : "-∞";
        var r = Round(n, dp);
        if (r == 0) r = 0;   // no "-0"
        return r.ToString("N" + dp.ToString(Us), Us);
    }

    /// <summary>
    /// Halves away from zero, on the value. <see cref="Math.Round(double, int, MidpointRounding)"/>
    /// takes no more than 15 places; past them a double holds no fraction
    /// worth rounding.
    /// </summary>
    public static double Round(double n, int dp = 0) =>
        Math.Round(n, Math.Clamp(dp, 0, 15), MidpointRounding.AwayFromZero);

    /// <summary>1.2M, 45.6K, or the whole number under 10,000.</summary>
    public static string Compact(double n)
    {
        var a = Math.Abs(n);
        if (a >= 1e6) return Num(n / 1e6, 1) + "M";
        if (a >= 1e4) return Num(n / 1e3, 1) + "K";
        return Int(n);
    }

    /// <summary>
    /// A value axis's label: 500, 5K, 2.5K, 20K, 1M, 1.5M. A tick is a
    /// round number (<c>Ticks.Nice</c>), so a ".0" would say nothing, and
    /// every chart's axis reads in thousands from a thousand up, whatever
    /// its top: a healing axis to 5,000 and a damage axis to 20,000 alike.
    /// </summary>
    public static string Axis(double n)
    {
        var a = Math.Abs(n);
        if (a >= 1e6) return Trim(Num(n / 1e6, 2)) + "M";
        if (a >= 1e3) return Trim(Num(n / 1e3, 2)) + "K";
        return Int(n);

        static string Trim(string s) => s.Contains('.') ? s.TrimEnd('0').TrimEnd('.') : s;
    }

    /// <summary>
    /// Unix milliseconds as a local date and time, if it is one a
    /// <see cref="DateTimeOffset"/> can hold: the one way in from a time of
    /// the world, so a time read from a damaged file cannot throw.
    /// </summary>
    public static bool TryLocal(double ms, out DateTimeOffset local)
    {
        local = default;
        if (!double.IsFinite(ms)) return false;
        var t = Math.Truncate(ms);
        if (t < DateTimeOffset.MinValue.ToUnixTimeMilliseconds() || t > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds())
            return false;
        try
        {
            local = DateTimeOffset.FromUnixTimeMilliseconds((long)t).ToLocalTime();
            return true;
        }
        catch (ArgumentOutOfRangeException) { return false; }   // the offset pushed it past the end
    }

    /// <summary>A time of day, local: 21:07:45. Only for when something happened
    /// in the world; a measurement is drawn with <see cref="Elapsed"/>.</summary>
    public static string Clock(double ms) =>
        TryLocal(ms, out var d) ? d.ToString("HH':'mm':'ss", Us) : "—";

    /// <summary>A local date: 2026-07-30.</summary>
    public static string Day(double ms) =>
        TryLocal(ms, out var d) ? d.ToString("yyyy'-'MM'-'dd", Us) : "—";

    /// <summary>
    /// When something on disk was recorded, local, to the second, as a list
    /// of files says it: "Nov 18, 21:35:04 – 22:37:15". The end is a time of
    /// day alone, on whatever day it fell. Empty when either end is no time
    /// a clock can show.
    /// </summary>
    public static string Span(double from, double to) =>
        TryLocal(from, out var a) && TryLocal(to, out var b)
            ? a.ToString("MMM d', 'HH':'mm':'ss", Us) + " – " + b.ToString("HH':'mm':'ss", Us)
            : "";

    /// <summary>When something still going on began, as <see cref="Span"/>
    /// writes a finished one: "Nov 24, 21:35:04 – now". Empty for no time a
    /// clock can show.</summary>
    public static string Since(double from) =>
        TryLocal(from, out var a) ? a.ToString("MMM d', 'HH':'mm':'ss", Us) + " – now" : "";

    /// <summary>
    /// A file's size as a list of files says it: "empty", whole kilobytes
    /// rounded up ("1 KB" for a few bytes), and from a megabyte on, megabytes
    /// to the tenth ("2.7 MB"). Kilo is 1,024.
    /// </summary>
    public static string Size(long bytes) =>
        bytes <= 0 ? "empty"
        : bytes >= 1024 * 1024 ? Num(bytes / (1024.0 * 1024), 1) + " MB"
        : Int(Math.Max(1, Math.Ceiling(bytes / 1024.0))) + " KB";

    /// <summary>
    /// Milliseconds since the zero → the label Zerg reads time in: <c>m:ss</c>
    /// under an hour, <c>h:mm:ss</c> over. The leading field is unpadded, so
    /// <c>3:07</c> cannot be misread as a time of day.
    ///
    /// <para>With <paramref name="tenths"/>, <c>3:07.4</c>: for a span that
    /// was measured (a kill, a run), not a place on the timeline. Tenths are
    /// cut, as the seconds are, never rounded up: a clock does not read a
    /// second before it has passed. Finer digits are not printed: a time is
    /// when the packet reached the PC, and past the tenth that is the
    /// connection's, not the fight's.</para>
    /// </summary>
    public static string Elapsed(double ms, bool tenths = false)
    {
        if (!double.IsFinite(ms)) return "—";
        var (h, m, s, d) = Parts(ms);
        var text = h > 0
            ? string.Create(Us, $"{h}:{m:00}:{s:00}")
            : string.Create(Us, $"{m}:{s:00}");
        if (tenths) text += Tenth(d);
        return ms <= (tenths ? -100 : -1000) ? "-" + text : text;
    }

    /// <summary>
    /// The same clock at a fixed width: <c>MM:SS</c>, and <c>H:MM:SS</c> past
    /// the hour. For a readout that is watched: a figure that changes width at
    /// 0:59 → 1:00 shifts every digit beside it. <paramref name="tenths"/> as
    /// for <see cref="Elapsed"/>.
    /// </summary>
    public static string Stopwatch(double ms, bool tenths = false)
    {
        if (!double.IsFinite(ms)) return "—";
        var (h, m, s, d) = Parts(ms);
        var text = h > 0 ? string.Create(Us, $"{h}:{m:00}:{s:00}") : string.Create(Us, $"{m:00}:{s:00}");
        return tenths ? text + Tenth(d) : text;
    }

    /// <summary>The tenths of a <see cref="Stopwatch"/> alone, <c>.9</c>: for
    /// a clock that draws them apart from its seconds.</summary>
    public static string Tenths(double ms) =>
        double.IsFinite(ms) ? Tenth(Parts(ms).D) : "";

    static string Tenth(long d) => "." + (char)('0' + d);

    /// <summary>Whole hours, minutes and seconds in |<paramref name="ms"/>|,
    /// and the whole tenths of a second past them.</summary>
    static (long H, long M, long S, long D) Parts(double ms)
    {
        var t = (long)Math.Min(Math.Floor(Math.Abs(ms) / 100), long.MaxValue / 2);
        var sec = t / 10;
        return (sec / 3600, sec % 3600 / 60, sec % 60, t % 10);
    }

    /// <summary>Seconds → "1h 5m", "4m 07s", or under a minute to the tenth,
    /// "42.4s" (a difference between two times printed to the tenth).</summary>
    public static string Duration(double sec)
    {
        if (!double.IsFinite(sec)) return "—";
        sec = Math.Max(0, sec);
        if (Round(sec, 1) < 60) return Num(sec, 1) + "s";
        var (h, m, s, _) = Parts(Round(sec) * 1000);
        if (h > 0) return string.Create(Us, $"{h}h {m}m");
        return string.Create(Us, $"{m}m {s:00}s");
    }
}
