using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using VoltTray.Poc.Shared.Presentation;
using VoltTray.Poc.Shared.Tokens;
using VoltTray.Poc.WebView2.Bridge;
using VoltTray.Poc.WebView2.Serialization;
using WebView2Control = Microsoft.Web.WebView2.WinForms.WebView2;

namespace VoltTray.Poc.WebView2.Popover;

internal sealed class WebView2PopoverHost : IDisposable
{
    private const string EmbeddedHtmlResourceName = "VoltTray.Poc.WebView2.Assets.popover.html";
    private const string InitialPayloadToken = "/*__INITIAL_PAYLOAD__*/null";
    private const int ShowGraceMs = 250;
    private static readonly TimeSpan BrowserExitTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RenderAckTimeout = TimeSpan.FromSeconds(15);

    private static readonly Lazy<string> HtmlTemplate = new(LoadHtmlTemplate);

    private readonly string _userDataFolder;
    private PopoverHostForm? _form;
    private WebView2Control? _webView;
    private CoreWebView2Environment? _environment;
    private TaskCompletionSource<bool>? _browserExitedTcs;
    private TaskCompletionSource<bool>? _paintedTcs;
    private TaskCompletionSource<bool>? _tabDoneTcs;
    private TaskCompletionSource<bool>? _themeDoneTcs;
    private TaskCompletionSource<int>? _hoverDoneTcs;
    private Func<WebViewClientMessage, Task>? _clientMessageHandler;
    private Func<Task>? _autoHideHandler;
    private bool _suppressAutoHide;
    private DateTimeOffset _openedAt;
    private DateTimeOffset? _lastClosedAt;
    private int _seqCounter;

    public WebView2PopoverHost(string userDataFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userDataFolder);
        _userDataFolder = userDataFolder;
    }

    public bool IsOpen => _form is not null && !_form.IsDisposed;

    public bool IsToggleDebounced()
    {
        if (IsOpen || _lastClosedAt is not DateTimeOffset lastClosed)
        {
            return false;
        }

        return (DateTimeOffset.UtcNow - lastClosed).TotalMilliseconds < PocLayoutTokens.PopoverDebounceMs;
    }

    public async Task OpenAsync(
        PopoverLayoutState initialState,
        Func<WebViewClientMessage, Task> onClientMessage,
        Func<Task>? onAutoHide = null,
        bool suppressAutoHide = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(initialState);
        ArgumentNullException.ThrowIfNull(onClientMessage);

        if (IsOpen)
        {
            await CloseAndWaitForProcessExitAsync().ConfigureAwait(true);
        }

        _clientMessageHandler = onClientMessage;
        _autoHideHandler = onAutoHide;
        _suppressAutoHide = suppressAutoHide;
        _openedAt = DateTimeOffset.UtcNow;

        Color surfaceColor = ColorTranslator.FromHtml(initialState.Palette.Surface);
        var form = new PopoverHostForm(showWithoutActivation: suppressAutoHide)
        {
            Text = PocCopyTokens.AppTitle,
            FormBorderStyle = FormBorderStyle.None,
            ShowInTaskbar = false,
            TopMost = true,
            StartPosition = FormStartPosition.Manual,
            ClientSize = new Size(PocLayoutTokens.PopoverWidth, PocLayoutTokens.PopoverCardHeight),
            BackColor = surfaceColor
        };

        Rectangle workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        int margin = PocLayoutTokens.PopoverEdgeMarginPx;
        int x = Math.Max(workArea.Left + margin, workArea.Right - form.Width - margin);
        int y = Math.Max(workArea.Top + margin, workArea.Bottom - form.Height - margin);
        form.Location = new Point(x, y);
        form.Deactivate += OnFormDeactivate;

        var webView = new WebView2Control
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = surfaceColor
        };
        form.Controls.Add(webView);

        _form = form;
        _webView = webView;
        _paintedTcs = new TaskCompletionSource<bool>();
        var exitTcs = new TaskCompletionSource<bool>();
        _browserExitedTcs = exitTcs;

        form.Show();

        Directory.CreateDirectory(_userDataFolder);
        CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(null, _userDataFolder).ConfigureAwait(true);
        _environment = environment;
        environment.BrowserProcessExited += (_, _) => exitTcs.TrySetResult(true);

        await webView.EnsureCoreWebView2Async(environment).ConfigureAwait(true);

        CoreWebView2 core = webView.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.WebMessageReceived += OnWebMessageReceived;

        string fiveDaySvg = ScottPlotSvgChartBuilder.BuildFiveDaySvg(initialState.FiveDayBars, initialState.Palette);
        var payload = new WebViewPopoverPayload(
            Layout: initialState,
            FiveDayChartSvg: fiveDaySvg,
            Copy: WebViewCopyStrings.Default,
            AckType: "painted",
            Seq: NextSeq());

        string initialJson = JsonSerializer.Serialize(payload, WebView2JsonContext.Default.WebViewPopoverPayload);
        string html = HtmlTemplate.Value.Replace(InitialPayloadToken, initialJson, StringComparison.Ordinal);
        webView.NavigateToString(html);

        await _paintedTcs.Task.WaitAsync(RenderAckTimeout, cancellationToken).ConfigureAwait(true);
    }

    public async Task PushStateAsync(
        PopoverLayoutState state,
        string? ackType = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (_webView?.CoreWebView2 is null || _form is null || _form.IsDisposed)
        {
            return;
        }

        _form.ApplySurfaceColor(ColorTranslator.FromHtml(state.Palette.Surface));
        _webView.DefaultBackgroundColor = ColorTranslator.FromHtml(state.Palette.Surface);

        TaskCompletionSource<bool>? ackTcs = null;
        string? seq = null;
        if (string.Equals(ackType, "tabDone", StringComparison.Ordinal))
        {
            _tabDoneTcs = new TaskCompletionSource<bool>();
            ackTcs = _tabDoneTcs;
            seq = NextSeq();
        }
        else if (string.Equals(ackType, "themeDone", StringComparison.Ordinal))
        {
            _themeDoneTcs = new TaskCompletionSource<bool>();
            ackTcs = _themeDoneTcs;
            seq = NextSeq();
        }

        string fiveDaySvg = state.ActiveTab == Shared.Telemetry.HistoryViewTab.FiveDays
            ? ScottPlotSvgChartBuilder.BuildFiveDaySvg(state.FiveDayBars, state.Palette)
            : string.Empty;

        var payload = new WebViewPopoverPayload(
            Layout: state,
            FiveDayChartSvg: fiveDaySvg,
            Copy: null,
            AckType: ackType,
            Seq: seq);

        string json = JsonSerializer.Serialize(payload, WebView2JsonContext.Default.WebViewPopoverPayload);
        _webView.CoreWebView2.PostWebMessageAsJson(json);

        if (ackTcs is not null)
        {
            await ackTcs.Task.WaitAsync(RenderAckTimeout, cancellationToken).ConfigureAwait(true);
        }
    }

    public async Task<int> ProbeDayTooltipsAsync(int count, CancellationToken cancellationToken = default)
    {
        if (_webView?.CoreWebView2 is null)
        {
            return 0;
        }

        _hoverDoneTcs = new TaskCompletionSource<int>();
        string seq = NextSeq();
        string script = string.Create(
            CultureInfo.InvariantCulture,
            $"window.voltTray.probeDayTooltips({count}, '{seq}');");

        await _webView.CoreWebView2.ExecuteScriptAsync(script).ConfigureAwait(true);
        return await _hoverDoneTcs.Task.WaitAsync(RenderAckTimeout, cancellationToken).ConfigureAwait(true);
    }

    public async Task CloseAndWaitForProcessExitAsync()
    {
        if (_form is null && _webView is null && _environment is null)
        {
            return;
        }

        _lastClosedAt = DateTimeOffset.UtcNow;

        if (_form is not null)
        {
            _form.Deactivate -= OnFormDeactivate;
        }

        if (_webView is not null)
        {
            if (_webView.CoreWebView2 is not null)
            {
                _webView.CoreWebView2.WebMessageReceived -= OnWebMessageReceived;
            }

            _form?.Controls.Remove(_webView);
            _webView.Dispose();
            _webView = null;
        }

        if (_form is not null)
        {
            if (!_form.IsDisposed)
            {
                _form.Close();
                _form.Dispose();
            }

            _form = null;
        }

        TaskCompletionSource<bool>? exitTcs = _browserExitedTcs;
        _environment = null;
        _browserExitedTcs = null;

        if (exitTcs is not null)
        {
            try
            {
                await exitTcs.Task.WaitAsync(BrowserExitTimeout).ConfigureAwait(true);
            }
            catch (TimeoutException)
            {
                // Bounded wait to avoid hanging if OS delays process teardown notification.
            }
        }
    }

    public void Dispose()
    {
        if (_form is not null)
        {
            _form.Deactivate -= OnFormDeactivate;
        }

        if (_webView is not null)
        {
            if (_webView.CoreWebView2 is not null)
            {
                _webView.CoreWebView2.WebMessageReceived -= OnWebMessageReceived;
            }

            _webView.Dispose();
            _webView = null;
        }

        if (_form is not null && !_form.IsDisposed)
        {
            _form.Close();
            _form.Dispose();
            _form = null;
        }

        _environment = null;
        _browserExitedTcs = null;
    }

    private void OnFormDeactivate(object? sender, EventArgs e)
    {
        if (_suppressAutoHide || _form is null || _form.IsDisposed)
        {
            return;
        }

        if ((DateTimeOffset.UtcNow - _openedAt).TotalMilliseconds < ShowGraceMs)
        {
            return;
        }

        _ = _autoHideHandler?.Invoke();
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        WebViewClientMessage? message = JsonSerializer.Deserialize(
            e.WebMessageAsJson,
            WebView2JsonContext.Default.WebViewClientMessage);

        if (message is null)
        {
            return;
        }

        switch (message.Type)
        {
            case "painted":
                _paintedTcs?.TrySetResult(true);
                break;
            case "tabDone":
                _tabDoneTcs?.TrySetResult(true);
                break;
            case "themeDone":
                _themeDoneTcs?.TrySetResult(true);
                break;
            case "hoverDone":
                int probed = ParseHoverCount(message.Seq ?? message.Value);
                _hoverDoneTcs?.TrySetResult(probed);
                break;
            default:
                _ = _clientMessageHandler?.Invoke(message);
                break;
        }
    }

    private string NextSeq()
    {
        _seqCounter++;
        return _seqCounter.ToString(CultureInfo.InvariantCulture);
    }

    private static int ParseHoverCount(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 0;
        }

        int colonIdx = raw.LastIndexOf(':');
        string segment = colonIdx >= 0 ? raw[(colonIdx + 1)..] : raw;
        return int.TryParse(segment, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) ? count : 0;
    }

    private static string LoadHtmlTemplate()
    {
        Assembly assembly = Assembly.GetExecutingAssembly();
        using Stream? stream = assembly.GetManifestResourceStream(EmbeddedHtmlResourceName);
        if (stream is null)
        {
            throw new InvalidOperationException($"Missing embedded resource '{EmbeddedHtmlResourceName}'.");
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
