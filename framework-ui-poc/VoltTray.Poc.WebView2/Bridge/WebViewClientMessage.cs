namespace VoltTray.Poc.WebView2.Bridge;

public sealed record WebViewClientMessage(
    string Type,
    string? Value = null,
    string? Seq = null);
