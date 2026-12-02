using System.Text.Json.Serialization;
using VoltTray.Poc.WebView2.Bridge;

namespace VoltTray.Poc.WebView2.Serialization;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(WebViewPopoverPayload))]
[JsonSerializable(typeof(WebViewClientMessage))]
internal sealed partial class WebView2JsonContext : JsonSerializerContext;
