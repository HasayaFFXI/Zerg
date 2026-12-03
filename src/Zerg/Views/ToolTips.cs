using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Zerg.Views;

/// <summary>
/// Shuts every tooltip that is open.
///
/// <para>A tooltip is a window of its own, and WPF shuts it when the pointer
/// leaves its element. An element hidden from under a pointer that has not
/// moved (a section changed by a key, a tab pressed by UI Automation, the
/// page swapped while the pointer rests) is never left, so its tooltip stays,
/// topmost, over whatever replaced it, the game included. A change of what
/// the page shows calls this.</para>
/// </summary>
public static class ToolTips
{
    public static void CloseAll()
    {
        foreach (var source in PresentationSource.CurrentSources)
            if (source is HwndSource { IsDisposed: false, RootVisual: { } root } && Find(root) is { IsOpen: true } tip)
                tip.IsOpen = false;
    }

    /// <summary>The tooltip a popup's window holds: near its root, under the popup's own frame.</summary>
    static ToolTip? Find(DependencyObject node, int depth = 0)
    {
        if (node is ToolTip tip) return tip;
        if (depth > 4 || node is not Visual) return null;
        for (int i = 0, n = VisualTreeHelper.GetChildrenCount(node); i < n; i++)
            if (Find(VisualTreeHelper.GetChild(node, i), depth + 1) is { } found)
                return found;
        return null;
    }
}
