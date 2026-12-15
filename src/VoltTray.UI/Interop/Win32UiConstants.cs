namespace VoltTray.UI.Interop;

internal static class Win32UiConstants
{
    public const uint TrayIconId = 1001;
    public const uint WmTrayIcon = 0x0400 + 101;
    public const uint WmPillRefresh = 0x0400 + 102;
    public const uint WmPillHide = 0x0400 + 103;
    public const uint WmUiaRefresh = 0x0400 + 104;
    public const string TaskbarCreatedMessageName = "TaskbarCreated";
    public const string TrayHostWindowClass = "VoltTray_TrayHostWindow";
    public const string TrayHostWindowTitle = "VoltTray Tray Host";
    public const string PopoverWindowClass = "VoltTray_OptionCPopover";
    public const string TaskbarPillWindowClass = "VoltTray_TaskbarPill";
    public const string TaskbarPillWindowTitle = "VoltTray Taskbar Pill";
    public const string ShellTrayWndClass = "Shell_TrayWnd";
    public const string TrayNotifyWndClass = "TrayNotifyWnd";
    public const string StartButtonClass = "Start";
    public const string ReBarWindowClass = "ReBarWindow32";
    public const string TaskSwWindowClass = "MSTaskSwWClass";
    public const string Win11CompositionBridgeClass = "Windows.UI.Composition.DesktopWindowContentBridge";
    public const string ProgmanWindowClass = "Progman";
    public const string WorkerWWindowClass = "WorkerW";
    public const string SecondaryShellTrayWndClass = "Shell_SecondaryTrayWnd";
    public const int ZOrderScanLimit = 64;
    public const int ClassNameBufferLength = 128;

    public const int Dpi100 = 96;
    public const int Dpi125 = 120;
    public const int Dpi150 = 144;
    public const int Dpi200 = 192;

    public const ushort ColorPlanesSingle = 1;
    public const ushort BitsPerPixel32 = 32;

    public const uint PillHitTestAlpha = 0x01000000;
    public const int PillDefaultWidthPx = 80;
    public const int PillDefaultHeightPx = 34;
    public const int PillDefaultRightMarginFallbackPx = 220;
    public const int PillEdgeGapPx = 6;

    public const uint MenuCmdOpen = 1001;
    public const uint MenuCmdToggleUsb = 1002;
    public const uint MenuCmdBatteryTest = 1003;
    public const uint MenuCmdToggleBeeper = 1004;
    public const uint MenuCmdExit = 1005;
    public const uint MenuCmdToggleTheme = 1006;
    public const uint MenuCmdToggleIconMode = 1007;
    public const uint MenuCmdSettings = 1008;
    public const int ContextMenuRowCount = 8;
    public const int ContextMenuChromeHeightPx = 32;

    public const string TooltipsClassName = "tooltips_class32";
    public const uint TtsAlwaysTip = 0x01u;
    public const uint TtsNoPrefix = 0x02u;
    public const uint TtmActivate = 0x0401u;
    public const uint TtmSetDelayTime = 0x0403u;
    public const uint TtmTrackActivate = 0x0411u;
    public const uint TtmTrackPosition = 0x0412u;
    public const uint TtdtInitial = 3u;
    public const uint TtmAddToolW = 0x0432u;
    public const uint TtmUpdateTipTextW = 0x0439u;
    public const uint TtmSetMaxTipWidth = 0x0418u;
    public const uint TtfIdIsHwnd = 0x0001u;
    public const uint TtfTrack = 0x0020u;
    public const uint TtfAbsolute = 0x0080u;
    public const int TooltipMaxWidthPx = 320;
    public const int TooltipInitialDelayMs = 300;
    public const int TooltipAbovePillOffsetPx = 30;
    public const int TooltipScreenEdgeMarginPx = 4;

    public const uint HcfHighContrastOn = 0x00000001u;

    public const int BalloonTitleMaxLength = 63;
    public const int BalloonMessageMaxLength = 255;
    public const int TemporaryBalloonCleanupMs = 10_000;

    public const uint WmQuit = 0x0012u;
    public const uint EventObjectLocationChange = 0x800Bu;
    public const uint WinEventOutOfContext = 0x0000u;
    public const uint WinEventSkipOwnProcess = 0x0002u;

    public const string SystemTrayFrameClassName = "SystemTray.SystemTrayFrame";
    public const string SystemTrayFrameGridAutomationId = "SystemTrayFrameGrid";
    public const string ClockButtonAutomationId = "NotificationCenterButton";
    public const string ControlCenterButtonAutomationId = "ControlCenterButton";
    public const string ClockSpacerAutomationId = "VoltTrayClockSpacer";
    public const string SystemTrayIconAutomationId = "SystemTrayIcon";
    public const string ClockOmniButtonLeftClassName = "SystemTray.OmniButtonLeft";
    public const string ControlCenterOmniButtonRightClassName = "SystemTray.OmniButtonRight";
    public const string ControlCenterAccentButtonClassName = "SystemTray.AccentButton";
    public const string SystemTrayNormalButtonClassName = "SystemTray.NormalButton";

    public const int UiaDebounceMs = 50;
    public const int UiaQueryBudgetMs = 200;
    public const int UiaBlackoutCooldownMs = 1500;
    public const int UiaMaxConsecutiveOverBudgetQueries = 3;
    public const int UiaThreadJoinTimeoutMs = 1000;

    public const string ShellBridgeSharedMemoryName = @"Local\VoltTray_ShellBridge_v1";
    public const string ShellBridgeWakeEventName = @"Local\VoltTray_ShellBridge_Wake_v1";
    public const string ShellBridgeDllFileName = "VoltTray.ShellBridge.dll";
    public const string ShellBridgeAppFolderName = "VoltTray";
    public const string ShellBridgeSubfolderName = "bridge";
    public const string ShellBridgeEndpointName = "VisualDiagConnection1";
    public const string ShellBridgeXamlLibraryName = "Windows.UI.Xaml.dll";
    public const string ShellBridgeInitProcName = "InitializeXamlDiagnosticsEx";
    public const string ShellBridgeTapClsid = "{7E8B4F91-2C6A-4D3E-9A51-8F2D1C6E4A10}";
    public const uint ShellBridgeSharedMagic = 0x56545342u;
    public const uint ShellBridgeSharedVersion = 1u;
    public const int ShellBridgeDetachWaitMs = 400;
    public const nuint PillFullscreenCheckTimerId = 1u;
    public const uint PillFullscreenCheckIntervalMs = 200u;
}
