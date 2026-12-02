using VoltTray.Poc.Shared.Presentation;

namespace VoltTray.Poc.WebView2.Bridge;

public sealed record WebViewPopoverPayload(
    PopoverLayoutState Layout,
    string FiveDayChartSvg,
    WebViewCopyStrings? Copy = null,
    string? AckType = null,
    string? Seq = null);
