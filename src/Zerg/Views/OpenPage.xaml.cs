using System.Windows.Controls;

namespace Zerg.Views;

/// <summary>The View page: where a parse is opened or dropped, before one
/// is picked. Its data context is the <see cref="MainViewModel"/>.</summary>
public partial class OpenPage : UserControl
{
    public OpenPage() => InitializeComponent();
}
