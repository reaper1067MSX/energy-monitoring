namespace VoltTray.Infrastructure.OS;

internal static class Win32NotificationConstants
{
    public const string ToastXmlTemplate =
        "<toast{0}><visual><binding template=\"ToastGeneric\"><text>{1}</text><text>{2}</text></binding></visual>{3}</toast>";

    public const string CriticalScenarioAttribute = " scenario=\"urgent\"";
    public const string ToastDispatchFailurePrefix = "WindowsNotificationPort.ShowNotification toast failed: ";

    public const string ToastArgOpenPopover = "open-popover";
    public const string ToastArgMuteAlarm = "mute-alarm";
    public const string ToastArgOpenOutages = "open-outages";
    public const string ToastArgRetryUsb = "retry-usb";
    public const string ToastArgOpenSettings = "open-settings";
    public const string ToastArgDismiss = "dismiss";

    public const string PowerOutageActionsXml =
        "<actions><action content=\"Open VoltTray\" arguments=\"open-popover\" activationType=\"foreground\"/><action content=\"Mute alarm\" arguments=\"mute-alarm\" activationType=\"foreground\"/></actions>";
    public const string AcRestoredActionsXml =
        "<actions><action content=\"Outage Days\" arguments=\"open-outages\" activationType=\"foreground\"/><action content=\"Dismiss\" arguments=\"dismiss\" activationType=\"background\"/></actions>";
    public const string ConnectionLostActionsXml =
        "<actions><action content=\"Retry USB scan\" arguments=\"retry-usb\" activationType=\"foreground\"/><action content=\"Open Settings\" arguments=\"open-settings\" activationType=\"foreground\"/></actions>";

    public const char FirstPrintableAscii = ' ';
    public const char NonCharacterFffe = '\uFFFE';
    public const char NonCharacterFfff = '\uFFFF';

    public const string XmlAmpersand = "&amp;";
    public const string XmlLessThan = "&lt;";
    public const string XmlGreaterThan = "&gt;";
    public const string XmlQuote = "&quot;";
    public const string XmlApostrophe = "&apos;";
}
