using Avalonia.Controls;

namespace Aioros.Markup.Library;

public sealed partial class Panel : UserControl
{
    public Panel() => InitializeComponent();

    public TextBlock? Named => Caption;
}
