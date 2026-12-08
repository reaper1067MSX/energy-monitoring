using VoltTray.Core.Telemetry;

namespace VoltTray.UI.Tokens.Themes;

public static class DarkThemeTokens
{
    public const string DefaultTrayColor = "#9CA3AF";

    public static readonly ThemePalette Palette = new(
        Surface: "#1B1D24",
        SurfaceInset: "#262933",
        Border: "#323644",
        BorderStrong: "#323644",
        Text: "#F4F4F5",
        TextMuted: "#A1A1AA",
        Accent: "#5BB8E8",
        OnAccent: "#09131C",
        ButtonSecondary: "#262933",
        Hover: "#2E323E",
        Danger: "#D96B78",
        Warning: "#E5B352",
        OnWarning: "#231702",
        Ok: "#4EC49A",
        OkChipBg: "#1A2B26",
        OkChipText: "#4EC49A",
        ToggleKnobOn: "#09131C",
        Taskbar: "#1C1C1C",
        Icon: "#F4F4F5",
        SurfaceSubtle: "#2E323E",
        BorderSubtle: "#2B2F3C",
        AccentTint: "#1C2A36",
        WarningTint: "#2D2619",
        DangerSolid: "#B8424F",
        OnDangerSolid: "#FFFFFF",
        DangerTint: "#2E1E22",
        OnOk: "#062016",
        OnDanger: "#1E090D");

    public static readonly IReadOnlyDictionary<UpsOperationalState, string> TrayStateColors =
        new Dictionary<UpsOperationalState, string>
        {
            [UpsOperationalState.LineNormal] = "#4EC49A",
            [UpsOperationalState.OnBattery] = "#E5B352",
            [UpsOperationalState.BatteryLow] = "#B8424F",
            [UpsOperationalState.ChargingAvr] = "#E5B352",
            [UpsOperationalState.Fault] = "#D96B78",
            [UpsOperationalState.Paused] = "#9CA3AF"
        };
}
