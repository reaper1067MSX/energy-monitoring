using System.Globalization;
using Windows.Win32;
using Windows.Win32.Foundation;
using VoltTray.Core.Diagnostics;

namespace VoltTray.UI.Interop;

internal static class Win32UiLanguageProvider
{
    public static unsafe CultureInfo? TryGetPreferredCulture(ITelemetryDiagnosticSink? diagnosticSink = null)
    {
        try
        {
            uint languageCount = 0;
            uint bufferLength = 0;

            PInvoke.GetUserPreferredUILanguages(
                PInvoke.MUI_LANGUAGE_NAME,
                &languageCount,
                default,
                &bufferLength);

            if (bufferLength == 0 || languageCount == 0)
            {
                return null;
            }

            char[] buffer = new char[bufferLength];
            fixed (char* bufferPtr = buffer)
            {
                if (!PInvoke.GetUserPreferredUILanguages(
                    PInvoke.MUI_LANGUAGE_NAME,
                    out languageCount,
                    new PZZWSTR(bufferPtr),
                    ref bufferLength))
                {
                    return null;
                }
            }

            int firstNull = Array.IndexOf(buffer, '\0');
            if (firstNull <= 0)
            {
                return null;
            }

            string primaryTag = new(buffer, 0, firstNull);
            return CultureInfo.GetCultureInfo(primaryTag);
        }
        catch (Exception ex) when (ex is CultureNotFoundException or EntryPointNotFoundException or DllNotFoundException)
        {
            diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"Win32UiLanguageProvider.TryGetPreferredCulture failed: {ex.GetType().Name}: {ex.Message}");
            return null;
        }
    }
}
