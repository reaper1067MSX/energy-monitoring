using Avalonia;
using Avalonia.Styling;
using VoltTray.UI.Models;

namespace VoltTray.UI.Themes;

internal sealed class VoltTrayResourceCoordinator : IThemeResourceCoordinator
{
    public void EnsureLoaded(Application app, UITheme theme)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (!app.Resources.ContainsKey(ThemeResourceTokens.LoadedMarker))
        {
            app.Resources.MergedDictionaries.Add(VoltTrayThemeDictionaryBuilder.Build());
            app.Resources.MergedDictionaries.Add(new Icons());
            app.Styles.Add(new VoltTrayStyles());
            app.Resources[ThemeResourceTokens.LoadedMarker] = true;
        }

        ApplyTheme(app, theme);
    }

    public void ApplyTheme(Application app, UITheme theme)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (!app.Resources.ContainsKey(ThemeResourceTokens.LoadedMarker))
        {
            EnsureLoaded(app, theme);
            return;
        }

        app.RequestedThemeVariant = theme == UITheme.Light ? ThemeVariant.Light : ThemeVariant.Dark;
    }
}
