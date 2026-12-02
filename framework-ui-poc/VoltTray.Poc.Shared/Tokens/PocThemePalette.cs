using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Tokens;

public sealed record PocThemePalette(
    string DefaultTrayColor,
    string Surface,
    string SurfaceInset,
    string Border,
    string BorderStrong,
    string Text,
    string TextMuted,
    string Accent,
    string OnAccent,
    string ButtonSecondary,
    string Hover,
    string Danger,
    string Warning,
    string OnWarning,
    string Ok,
    string OkChipBg,
    string OkChipText,
    string ToggleKnobOn,
    string Taskbar,
    string Icon,
    string AmberChipBg,
    string RedChipBg,
    string CyanChipBg,
    string CyanChipText,
    string NeutralChipBg,
    string TooltipBg,
    string TooltipText)
{
    public const string TooltipBgHex = "#09090B";
    public const string TooltipTextHex = "#F4F4F5";

    public static PocThemePalette Dark { get; } = new(
        DefaultTrayColor: "#9AA0A6",
        Surface: "#1B1D24",
        SurfaceInset: "#262933",
        Border: "#323644",
        BorderStrong: "#434859",
        Text: "#F4F4F5",
        TextMuted: "#A1A1AA",
        Accent: "#38BDF8",
        OnAccent: "#082F49",
        ButtonSecondary: "#252832",
        Hover: "#303442",
        Danger: "#FB7185",
        Warning: "#FBBF24",
        OnWarning: "#1A1200",
        Ok: "#34D399",
        OkChipBg: "#123026",
        OkChipText: "#34D399",
        ToggleKnobOn: "#141414",
        Taskbar: "#1C1C1C",
        Icon: "#F4F4F5",
        AmberChipBg: "#4A3500",
        RedChipBg: "#4A1010",
        CyanChipBg: "#003B46",
        CyanChipText: "#7CC4FF",
        NeutralChipBg: "#3A3A3A",
        TooltipBg: TooltipBgHex,
        TooltipText: TooltipTextHex);

    public static PocThemePalette Light { get; } = new(
        DefaultTrayColor: "#5F6368",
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
        Icon: "#18181B",
        AmberChipBg: "#FFF1CC",
        RedChipBg: "#FFD8D8",
        CyanChipBg: "#D0E8F5",
        CyanChipText: "#005FB8",
        NeutralChipBg: "#E6E6E6",
        TooltipBg: TooltipBgHex,
        TooltipText: TooltipTextHex);

    public static IReadOnlyDictionary<UpsOperationalState, string> DarkTrayStateColors { get; } =
        new Dictionary<UpsOperationalState, string>
        {
            [UpsOperationalState.LineNormal] = "#6CCB5F",
            [UpsOperationalState.OnBattery] = "#FFB84D",
            [UpsOperationalState.BatteryLow] = "#FFB84D",
            [UpsOperationalState.ChargingAvr] = "#7CC4FF",
            [UpsOperationalState.Fault] = "#FF7B72"
        };

    public static IReadOnlyDictionary<UpsOperationalState, string> LightTrayStateColors { get; } =
        new Dictionary<UpsOperationalState, string>
        {
            [UpsOperationalState.LineNormal] = "#137A2C",
            [UpsOperationalState.OnBattery] = "#A65600",
            [UpsOperationalState.BatteryLow] = "#A65600",
            [UpsOperationalState.ChargingAvr] = "#005FB8",
            [UpsOperationalState.Fault] = "#C42B1C"
        };

    public static PocThemePalette ForMode(PocThemeMode mode) =>
        mode == PocThemeMode.Light ? Light : Dark;

    public static string GetTrayStateColor(UpsOperationalState state, PocThemeMode mode)
    {
        IReadOnlyDictionary<UpsOperationalState, string> map = mode == PocThemeMode.Light
            ? LightTrayStateColors
            : DarkTrayStateColors;
        if (map.TryGetValue(state, out string? color))
        {
            return color;
        }

        return ForMode(mode).DefaultTrayColor;
    }

    public (string BackgroundHex, string ForegroundHex) ResolveStatusChipColors(UpsOperationalState state) => state switch
    {
        UpsOperationalState.LineNormal => (OkChipBg, OkChipText),
        UpsOperationalState.OnBattery or UpsOperationalState.Paused => (AmberChipBg, Warning),
        UpsOperationalState.BatteryLow or UpsOperationalState.Fault => (RedChipBg, Danger),
        UpsOperationalState.ChargingAvr => (CyanChipBg, CyanChipText),
        _ => (NeutralChipBg, TextMuted)
    };
}
