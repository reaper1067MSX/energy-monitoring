using System.Globalization;
using System.Text;
using VoltTray.Core.Safety;
using VoltTray.Shared;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace VoltTray.Infrastructure.OS;

internal sealed class WinRtToastDispatcher : INativeToastDispatcher
{
    public void ShowToast(string title, string message, NotificationSeverity severity)
    {
        string toastXmlContent = BuildSanitizedToastXml(title, message, severity);
        var xmlDocument = new XmlDocument();
        xmlDocument.LoadXml(toastXmlContent);

        var notification = new ToastNotification(xmlDocument);
        ToastNotifier notifier = ToastNotificationManager.CreateToastNotifier(ApplicationDefaults.AppUserModelId);
        notifier.Show(notification);
    }

    internal static string BuildSanitizedToastXml(string? title, string? message, NotificationSeverity severity)
    {
        string safeTitle = SanitizeXmlText(title);
        string safeMessage = SanitizeXmlText(message);
        string scenarioAttribute = severity == NotificationSeverity.Critical
            ? Win32NotificationConstants.CriticalScenarioAttribute
            : string.Empty;

        return string.Format(
            CultureInfo.InvariantCulture,
            Win32NotificationConstants.ToastXmlTemplate,
            scenarioAttribute,
            safeTitle,
            safeMessage);
    }

    internal static string SanitizeXmlText(string? input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(input.Length);
        for (int i = 0; i < input.Length; i++)
        {
            char ch = input[i];
            if (char.IsHighSurrogate(ch))
            {
                if (i + 1 < input.Length && char.IsLowSurrogate(input[i + 1]))
                {
                    builder.Append(ch);
                    builder.Append(input[i + 1]);
                    i++;
                }

                continue;
            }

            if (char.IsLowSurrogate(ch)
                || (ch < Win32NotificationConstants.FirstPrintableAscii && ch != '\t' && ch != '\r' && ch != '\n')
                || ch == Win32NotificationConstants.NonCharacterFffe
                || ch == Win32NotificationConstants.NonCharacterFfff)
            {
                continue;
            }

            switch (ch)
            {
                case '&':
                    builder.Append(Win32NotificationConstants.XmlAmpersand);
                    break;
                case '<':
                    builder.Append(Win32NotificationConstants.XmlLessThan);
                    break;
                case '>':
                    builder.Append(Win32NotificationConstants.XmlGreaterThan);
                    break;
                case '"':
                    builder.Append(Win32NotificationConstants.XmlQuote);
                    break;
                case '\'':
                    builder.Append(Win32NotificationConstants.XmlApostrophe);
                    break;
                default:
                    builder.Append(ch);
                    break;
            }
        }

        return builder.ToString();
    }
}
