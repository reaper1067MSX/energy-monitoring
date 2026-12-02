using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace VoltTray.UI.Themes;

internal sealed partial class VoltTrayStyles : Styles
{
    public VoltTrayStyles()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
