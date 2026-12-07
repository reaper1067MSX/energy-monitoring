namespace VoltTray.Infrastructure.OS;

internal static class Win32NotificationConstants
{
    public const string ToastXmlTemplate =
        "<toast{0}><visual><binding template=\"ToastGeneric\"><text>{1}</text><text>{2}</text></binding></visual></toast>";

    public const string CriticalScenarioAttribute = " scenario=\"urgent\"";
    public const string ToastDispatchFailurePrefix = "WindowsNotificationPort.ShowNotification toast failed: ";

    public const char FirstPrintableAscii = ' ';
    public const char NonCharacterFffe = '\uFFFE';
    public const char NonCharacterFfff = '\uFFFF';

    public const string XmlAmpersand = "&amp;";
    public const string XmlLessThan = "&lt;";
    public const string XmlGreaterThan = "&gt;";
    public const string XmlQuote = "&quot;";
    public const string XmlApostrophe = "&apos;";
}
