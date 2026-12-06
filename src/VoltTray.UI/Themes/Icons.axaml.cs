using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace VoltTray.UI.Themes;

internal sealed partial class Icons : ResourceDictionary
{
    public Icons()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
