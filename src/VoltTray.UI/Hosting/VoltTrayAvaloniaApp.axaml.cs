using Avalonia;
using Avalonia.Markup.Xaml;

namespace VoltTray.UI.Hosting;

internal sealed partial class VoltTrayAvaloniaApp : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
