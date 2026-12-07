using System.Globalization;
using VoltTray.UI.Interop;

namespace VoltTray.UI.Tokens;

internal static class UiLocalizationCatalog
{
    public static CultureInfo ResolvePreferredCulture(Func<CultureInfo?>? nativeCultureProvider = null)
    {
        CultureInfo? preferred = nativeCultureProvider is not null
            ? nativeCultureProvider()
            : Win32UiLanguageProvider.TryGetPreferredCulture();

        return preferred ?? CultureInfo.CurrentUICulture;
    }

    public static bool IsSpanish(CultureInfo? culture = null)
    {
        CultureInfo resolved = culture ?? ResolvePreferredCulture();
        return resolved.TwoLetterISOLanguageName
            .Equals(LocalizationConstants.SpanishCulturePrefix, StringComparison.OrdinalIgnoreCase);
    }

    public static string Resolve(string english, string spanish, CultureInfo? culture = null) =>
        IsSpanish(culture) ? spanish : english;
}
