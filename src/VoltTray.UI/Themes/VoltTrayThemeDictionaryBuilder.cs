using Avalonia.Controls;
using Avalonia.Styling;
using VoltTray.UI.Models;

namespace VoltTray.UI.Themes;

internal static class VoltTrayThemeDictionaryBuilder
{
    public static ResourceDictionary Build()
    {
        var dictionary = new ResourceDictionary();
        dictionary.ThemeDictionaries[ThemeVariant.Dark] = BuildVariantDictionary(ThemeBrushCache.Dark);
        dictionary.ThemeDictionaries[ThemeVariant.Light] = BuildVariantDictionary(ThemeBrushCache.Light);
        return dictionary;
    }

    private static ResourceDictionary BuildVariantDictionary(ThemeBrushCache cache)
    {
        var variant = new ResourceDictionary();
        foreach (string key in ThemeResourceTokens.AllBrushKeys)
        {
            variant[key] = cache.GetBrush(key);
        }

        return variant;
    }
}
