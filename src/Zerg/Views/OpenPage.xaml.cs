using System.Windows.Controls;

namespace Zerg.Views;

/// <summary>The View page: the parses opened or exported lately, and where
/// another is opened or dropped, before one is picked, on an
/// <see cref="EmptyPage"/>. Its data context is the <see cref="MainViewModel"/>.</summary>
public partial class OpenPage : UserControl
{
    public OpenPage() => InitializeComponent();
}
