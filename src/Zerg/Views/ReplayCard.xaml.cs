using System.Windows.Controls;

namespace Zerg.Views;

/// <summary>
/// The Replay page: the newest event files in the folder being followed, a
/// press replaying one in a tab of its own, and a place to drop or browse
/// for any other, on an <see cref="EmptyPage"/>. Its data context is the
/// <see cref="MainViewModel"/>.
/// </summary>
public partial class ReplayCard : UserControl
{
    public ReplayCard() => InitializeComponent();
}
