using VoltTray.Core.Telemetry;

namespace VoltTray.UI.Tokens.Themes;

public static class LightThemeTokens
{
    public const string DefaultTrayColor = "#5F6368";

    public static readonly ThemePalette Palette = new(
        Surface: "#F8FAFC",
        SurfaceInset: "#FFFFFF",
        Border: "#DCE2EC",
        BorderStrong: "#CBD5E1",
        Text: "#18181B",
        TextMuted: "#52525B",
        Accent: "#0369A1",
        OnAccent: "#FFFFFF",
        ButtonSecondary: "#FFFFFF",
        Hover: "#F1F5F9",
        Danger: "#BE123C",
        Warning: "#B45309",
        OnWarning: "#FFFFFF",
        Ok: "#047857",
        OkChipBg: "#ECFDF5",
        OkChipText: "#047857",
        ToggleKnobOn: "#FFFFFF",
        Taskbar: "#F3F3F3",
        Icon: "#18181B");

    public static readonly IReadOnlyDictionary<UpsOperationalState, string> TrayStateColors =
        new Dictionary<UpsOperationalState, string>
        {
            [UpsOperationalState.LineNormal] = "#137A2C",
            [UpsOperationalState.OnBattery] = "#A65600",
            [UpsOperationalState.BatteryLow] = "#A65600",
            [UpsOperationalState.ChargingAvr] = "#005FB8",
            [UpsOperationalState.Fault] = "#C42B1C"
        };
}
