using System.Runtime.InteropServices;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using VoltTray.Core.Diagnostics;
using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;
using VoltTray.Infrastructure.DependencyInjection;
using VoltTray.Infrastructure.Diagnostics;
using VoltTray.Infrastructure.Hid;
using VoltTray.Infrastructure.OS;
using VoltTray.Infrastructure.Protocol;
using VoltTray.Infrastructure.Settings;
using VoltTray.UI.DependencyInjection;
using VoltTray.UI.Tray;

namespace VoltTray.Tests;

public class InfrastructureAdaptersTests
{
    private const int HardwareQueryAttemptCount = 3;
    private const int HardwareQueryDelayMs = 100;
    private const double MinimumValidInputVoltageAc = 50.0;
    private const double MinimumValidBatteryVoltageDc = 10.0;
    private const int UnavailableDeviceTimeoutMs = 100;

    [Fact]
    public void WindowsShutdownPort_DryRun_DoesNotTerminateOS_AndFiresCallback()
    {
        var port = new WindowsShutdownPort();
        string? message = null;
        port.OnDryRunExecuted = dryRunMessage => message = dryRunMessage;

        bool result = port.InitiateShutdown(dryRun: true, reason: "Power outage test");

        Assert.True(result);
        Assert.NotNull(message);
        Assert.Contains("[DRY-RUN]", message);
        Assert.Contains("Power outage test", message);
    }

    [Fact]
    public void WindowsNotificationPort_DispatchesNotificationAndRecordsHistory()
    {
        var port = new WindowsNotificationPort();
        WindowsNotificationPort.NotificationRecord? received = null;
        port.NotificationDispatched += record => received = record;

        port.ShowNotification("Batería Baja", "Quedan 3 minutos de autonomía", NotificationSeverity.Warning);

        Assert.NotNull(received);
        Assert.Equal("Batería Baja", received.Title);
        Assert.Equal("Quedan 3 minutos de autonomía", received.Message);
        Assert.Equal(NotificationSeverity.Warning, received.Severity);

        Assert.Single(port.History);
        Assert.Equal("Batería Baja", port.History[0].Title);
    }

    [Fact]
    public async Task Win32HidUpsPort_RealHardwareQuery_SucceedsIfHardwarePresent()
    {
        using var port = new Win32HidUpsPort();
        if (port.TryConnect())
        {
            for (int attemptIndex = 0; attemptIndex < HardwareQueryAttemptCount; attemptIndex++)
            {
                if (attemptIndex > 0)
                {
                    await Task.Delay(HardwareQueryDelayMs);
                }

                var telemetry = await port.ReadTelemetryAsync();
                Assert.NotNull(telemetry);
                Assert.True(telemetry.InputVoltageAc > MinimumValidInputVoltageAc);
                Assert.True(telemetry.BatteryVoltageDc > MinimumValidBatteryVoltageDc);
            }

            await Task.Delay(HardwareQueryDelayMs);
            byte[]? raw = await port.QueryRawAsync(VoltronicProtocolConstants.QueryStatusCommand);
            Assert.NotNull(raw);
            Assert.Equal(VoltronicProtocolConstants.FrameHeaderHash, raw[0]);
        }
    }

    [Fact]
    public void Win32HidUpsPort_InitialState_IsDisconnected()
    {
        using var port = new Win32HidUpsPort();

        Assert.False(port.IsConnected);
        Assert.Null(port.ActiveDevicePath);

        // Disconnect when already disconnected should be safe and idempotent
        port.Disconnect();
        Assert.False(port.IsConnected);
    }

    [Fact]
    public async Task Win32HidUpsPort_ReadTelemetryAsync_WhenDeviceUnavailable_ReturnsNullWithoutThrowing()
    {
        using var port = new Win32HidUpsPort(@"\\?\HID#NON_EXISTENT_UPS_DEVICE", allowAutoDiscovery: false);
        using var cts = new CancellationTokenSource(UnavailableDeviceTimeoutMs);

        var telemetry = await port.ReadTelemetryAsync(cancellationToken: cts.Token);

        Assert.Null(telemetry);
    }

    [Fact]
    public async Task SimulatedUpsDevicePort_GeneratesProtocolTFrame_AndHandlesCommands()
    {
        using var port = new SimulatedUpsDevicePort();

        Assert.True(port.IsConnected);
        Assert.NotNull(port.ActiveDevicePath);

        var initial = await port.ReadTelemetryAsync();
        Assert.NotNull(initial);
        Assert.False(initial.IsTestInProgress);

        bool beeperToggled = await port.ToggleBeeperAsync();
        Assert.True(beeperToggled);
        var afterBeeper = await port.ReadTelemetryAsync();
        Assert.NotNull(afterBeeper);
        Assert.NotEqual(initial.IsBeeperMuted, afterBeeper.IsBeeperMuted);

        bool testStarted = await port.TriggerSelfTestAsync();
        Assert.True(testStarted);

        var testTelemetry = await port.ReadTelemetryAsync();
        Assert.NotNull(testTelemetry);
        Assert.True(testTelemetry.IsTestInProgress);
    }

    [Fact]
    public void JsonUserSettingsStore_MalformedJson_RecordsDiagnosticAndReturnsDefaults()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"volttray-bad-settings-{Guid.NewGuid():N}.json");
        File.WriteAllText(tempPath, "{ not-valid-json");
        var sink = new RecordingDiagnosticSink();

        try
        {
            var store = new JsonUserSettingsStore(tempPath, sink);

            ThemePreference pref = store.LoadThemePreference();

            Assert.Equal(ThemePreference.Auto, pref);
            Assert.Equal(1, sink.Count);
            Assert.Contains("JsonUserSettingsStore.LoadDocument", sink.LastSummary, StringComparison.Ordinal);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

        private sealed class RecordingDiagnosticSink : ITelemetryDiagnosticSink
    {
        public int Count { get; private set; }
        public string? LastSummary { get; private set; }

        public void Record(
            ReadOnlySpan<byte> rawFrame,
            UpsTelemetry? domainTelemetry,
            TelemetryAnomalyKind? anomaly = null,
            string? uiSummary = null)
        {
            Count++;
            LastSummary = uiSummary;
        }

        public string? DumpRecent(int count = 16) => LastSummary;
    }

    public static IEnumerable<object[]> RecoverableToastExceptionsData()
    {
        yield return new object[] { new COMException("No COM host", unchecked((int)0x80040154)) };
        yield return new object[] { new PlatformNotSupportedException("WinRT unavailable") };
        yield return new object[] { new TypeLoadException("ToastNotifier missing") };
        yield return new object[] { new FileNotFoundException("WinMD not found") };
        yield return new object[] { new InvalidOperationException("No AUMID") };
    }

    [Fact]
    public void WinRtToastDispatcher_BuildSanitizedToastXml_StripsControlCharsEscapesEntitiesAndParsesCleanly()
    {
        string rawTitle = "Critical\x0001 & <Low>\uFFFE\tOK";
        string rawMessage = "Shutting\x0007 down \"now\" 'please'\r\n\uFFFF!";

        string criticalXml = WinRtToastDispatcher.BuildSanitizedToastXml(rawTitle, rawMessage, NotificationSeverity.Critical);
        string warningXml = WinRtToastDispatcher.BuildSanitizedToastXml(rawTitle, rawMessage, NotificationSeverity.Warning);

        Assert.DoesNotContain("\x0001", criticalXml, StringComparison.Ordinal);
        Assert.DoesNotContain("\x0007", criticalXml, StringComparison.Ordinal);
        Assert.DoesNotContain("\uFFFE", criticalXml, StringComparison.Ordinal);
        Assert.DoesNotContain("\uFFFF", criticalXml, StringComparison.Ordinal);
        Assert.Contains("\t", criticalXml, StringComparison.Ordinal);
        Assert.Contains("\r\n", criticalXml, StringComparison.Ordinal);
        Assert.Contains("&amp;", criticalXml, StringComparison.Ordinal);
        Assert.Contains("&lt;Low&gt;", criticalXml, StringComparison.Ordinal);
        Assert.Contains("&quot;now&quot;", criticalXml, StringComparison.Ordinal);
        Assert.Contains("&apos;please&apos;", criticalXml, StringComparison.Ordinal);

        XDocument criticalDoc = XDocument.Parse(criticalXml);
        XDocument warningDoc = XDocument.Parse(warningXml);
        Assert.Equal("urgent", criticalDoc.Root?.Attribute("scenario")?.Value);
        Assert.Null(warningDoc.Root?.Attribute("scenario"));

        string[] criticalTexts = criticalDoc.Descendants("text").Select(e => e.Value).ToArray();
        Assert.Equal(["Critical & <Low>\tOK", "Shutting down \"now\" 'please'\n!"], criticalTexts);
    }

    [Fact]
    public void WinRtToastDispatcher_BuildSanitizedToastXml_StripsUnpairedUtf16Surrogates_WhilePreservingValidSurrogatePairs()
    {
        string rawTitle = "High\uD800Mid\uDC00End\uD83D 🔋";
        string rawMessage = "Reversed\uDC00\uD800Pair 🔋";

        string xml = WinRtToastDispatcher.BuildSanitizedToastXml(rawTitle, rawMessage, NotificationSeverity.Critical);
        XDocument doc = XDocument.Parse(xml);

        string[] texts = doc.Descendants("text").Select(e => e.Value).ToArray();
        Assert.Equal(["HighMidEnd 🔋", "ReversedPair 🔋"], texts);
    }

    [Fact]
    public void WindowsNotificationPort_StandbyConstruction_DoesNotDispatchToastOrInvokeBalloon()
    {
        _ = new WinRtToastDispatcher();
        var toastSpy = new SpyToastDispatcher();
        var balloonSpy = new FakeBalloonPort();
        var sink = new RecordingDiagnosticSink();

        var port = new WindowsNotificationPort(toastSpy, balloonSpy, sink);

        Assert.Equal(0, toastSpy.Calls);
        Assert.Empty(balloonSpy.Calls);
        Assert.Equal(0, sink.Count);
        Assert.Empty(port.History);
    }

    [Theory]
    [MemberData(nameof(RecoverableToastExceptionsData))]
    public void WindowsNotificationPort_RecoverableToastFailure_LogsDiagnosticFallsBackToBalloonAndRecordsHistory(Exception exception)
    {
        var toastSpy = new SpyToastDispatcher { ExceptionToThrow = exception };
        var balloonSpy = new FakeBalloonPort();
        var sink = new RecordingDiagnosticSink();
        var port = new WindowsNotificationPort(toastSpy, balloonSpy, sink);

        WindowsNotificationPort.NotificationRecord? dispatched = null;
        port.NotificationDispatched += r => dispatched = r;

        port.ShowNotification("Critical low", "Shutting down", NotificationSeverity.Critical);

        Assert.Single(port.History);
        Assert.Equal("Critical low", port.History[0].Title);
        Assert.NotNull(dispatched);
        Assert.Equal(NotificationSeverity.Critical, dispatched.Severity);

        Assert.Equal(1, sink.Count);
        Assert.Contains(exception.GetType().Name, sink.LastSummary, StringComparison.Ordinal);

        Assert.Single(balloonSpy.Calls);
        Assert.Equal(("Critical low", "Shutting down", NotificationSeverity.Critical), balloonSpy.Calls[0]);
    }

    [Fact]
    public void WindowsNotificationPort_SuccessfulToast_DoesNotInvokeBalloonFallbackOrLogDiagnostic()
    {
        var toastSpy = new SpyToastDispatcher();
        var balloonSpy = new FakeBalloonPort();
        var sink = new RecordingDiagnosticSink();
        var port = new WindowsNotificationPort(toastSpy, balloonSpy, sink);

        WindowsNotificationPort.NotificationRecord? dispatched = null;
        port.NotificationDispatched += r => dispatched = r;

        port.ShowNotification("On battery", "12 min remaining", NotificationSeverity.Warning);

        Assert.Equal(1, toastSpy.Calls);
        Assert.Empty(balloonSpy.Calls);
        Assert.Equal(0, sink.Count);
        Assert.Single(port.History);
        Assert.NotNull(dispatched);
    }

    [Fact]
    public void DependencyInjection_InfrastructureAlone_AndWithUi_WiresOptionalAndLiveBalloonPortSafely()
    {
        // 1. Infrastructure-only registration resolves INotificationPort safely even without ITrayBalloonPort
        var infraOnlyServices = new ServiceCollection();
        infraOnlyServices.AddVoltTrayInfrastructure(() => new SimulatedUpsDevicePort());
        using (ServiceProvider infraProvider = infraOnlyServices.BuildServiceProvider())
        {
            Assert.Null(infraProvider.GetService<ITrayBalloonPort>());
            INotificationPort infraNotificationPort = infraProvider.GetRequiredService<INotificationPort>();
            Assert.IsType<WindowsNotificationPort>(infraNotificationPort);
        }

        // 2. Infrastructure + UI registration forwards ITrayBalloonPort -> ITrayIconView (TrayRenderer) into WindowsNotificationPort
        var combinedServices = new ServiceCollection();
        combinedServices.AddVoltTrayInfrastructure(() => new SimulatedUpsDevicePort());
        combinedServices.AddVoltTrayUi(enableTaskbarPill: true, showTrayIcon: false);
        combinedServices.AddSingleton<INativeToastDispatcher>(new SpyToastDispatcher
        {
            ExceptionToThrow = new COMException("Simulated WinRT failure")
        });

        using ServiceProvider combinedProvider = combinedServices.BuildServiceProvider();
        ITrayIconView trayIconView = combinedProvider.GetRequiredService<ITrayIconView>();
        ITrayBalloonPort balloonPort = combinedProvider.GetRequiredService<ITrayBalloonPort>();
        Assert.Same(trayIconView, balloonPort);
        Assert.IsType<TrayRenderer>(balloonPort);

        var probe = combinedProvider.GetRequiredService<InProcessTelemetryProbe>();
        var notificationPort = (WindowsNotificationPort)combinedProvider.GetRequiredService<INotificationPort>();
        trayIconView.UpdateIcon(UpsOperationalState.OnBattery, 20, dpi: 96);

        notificationPort.ShowNotification("Power outage", "Battery at 20%", NotificationSeverity.Warning);

        Assert.Single(notificationPort.History);
        Assert.Equal(1, probe.Count);
    }

    private sealed class SpyToastDispatcher : INativeToastDispatcher
    {
        public int Calls { get; private set; }
        public Exception? ExceptionToThrow { get; set; }

        public void ShowToast(string title, string message, NotificationSeverity severity)
        {
            Calls++;
            if (ExceptionToThrow != null)
            {
                throw ExceptionToThrow;
            }
        }
    }

    private sealed class FakeBalloonPort : ITrayBalloonPort
    {
        public List<(string Title, string Message, NotificationSeverity Severity)> Calls { get; } = new();

        public void ShowBalloon(string title, string message, NotificationSeverity severity)
        {
            Calls.Add((title, message, severity));
        }
    }
}
