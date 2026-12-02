using System.Globalization;

namespace VoltTray.UI.Tokens;

internal static class UiLocalizationCatalog
{
    public static bool IsSpanish(CultureInfo? culture = null)
    {
        CultureInfo resolved = culture ?? CultureInfo.CurrentUICulture;
        return resolved.TwoLetterISOLanguageName
            .Equals(LocalizationConstants.SpanishCulturePrefix, StringComparison.OrdinalIgnoreCase);
    }

    public static string Resolve(string english, string spanish, CultureInfo? culture = null) =>
        IsSpanish(culture) ? spanish : english;
}
