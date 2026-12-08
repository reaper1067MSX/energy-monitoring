using VoltTray.Shared;

namespace VoltTray.UI.Settings;

internal interface IShellLinkLauncher
{
    Result Launch(string uri);
}
