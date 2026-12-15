#pragma once

#include <cstdint>

namespace VoltTray::ShellBridge
{
    inline constexpr uint32_t kSharedMagic = 0x56545342u; // "VTSB"
    inline constexpr uint32_t kSharedVersion = 1u;

    inline constexpr wchar_t kSharedMemoryName[] = L"Local\\VoltTray_ShellBridge_v1";
    inline constexpr wchar_t kWakeEventName[] = L"Local\\VoltTray_ShellBridge_Wake_v1";
    inline constexpr wchar_t kSpacerName[] = L"VoltTrayClockSpacer";
    inline constexpr wchar_t kClockButtonName[] = L"NotificationCenterButton";

    // {7E8B4F91-2C6A-4D3E-9A51-8F2D1C6E4A10}
    inline constexpr wchar_t kTapClsidString[] = L"{7E8B4F91-2C6A-4D3E-9A51-8F2D1C6E4A10}";

    enum class BridgeRuntimeStatus : int32_t
    {
        Uninitialized = 0,
        Active = 1,
        FallbackUnavailable = 2,
        FallbackConflict = 3,
        Disconnecting = 4
    };

    enum class BridgeLayoutKind : int32_t
    {
        Unknown = 0,
        StackPanel = 1,
        Grid = 2
    };

    struct SharedSpacerState
    {
        uint32_t Magic;
        uint32_t Version;
        int32_t RequestedWidthPx;
        int32_t RequestedHeightPx;
        int32_t ActiveWidthPx;
        int32_t Status;
        uint32_t ExplorerPid;
        uint32_t ClientPid;
        int32_t LayoutKind;
        uint32_t Sequence;
        int32_t DisconnectRequested;
    };
}
