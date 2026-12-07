namespace VoltTray.UI.Hosting;

internal interface ITransparencyStatusProvider
{
    bool IsTransparencyEnabled();
    bool IsHighContrastEnabled() => false;
}
