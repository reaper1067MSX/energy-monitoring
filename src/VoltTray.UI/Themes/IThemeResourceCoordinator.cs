using Avalonia;
using VoltTray.UI.Models;

namespace VoltTray.UI.Themes;

internal interface IThemeResourceCoordinator
{
    void EnsureLoaded(Application app, UITheme theme);

    void ApplyTheme(Application app, UITheme theme);
}
