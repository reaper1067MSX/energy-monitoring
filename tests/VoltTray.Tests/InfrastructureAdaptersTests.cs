using System.Runtime.InteropServices;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using VoltTray.Core.Diagnostics;
using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;
using VoltTray.Infrastructure.DependencyInjection;
using VoltTray.Infrastructure.Diagnostics;
using VoltTray.Infrastructure.Hid;
using VoltTray.Infrastructure.OS;
using VoltTray.Infrastructure.Protocol;
using VoltTray.Infrastructure.Settings;
using VoltTray.Shared;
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
        Assert.IsType<WindowsStartupRegistrationPort>(combinedProvider.GetRequiredService<IStartupRegistrationPort>());
    }

    [Fact]
    public void WinRtToastDispatcher_BuildSanitizedToastXml_IncludesExpectedActionsPerNotificationKind()
    {
        string genericXml = WinRtToastDispatcher.BuildSanitizedToastXml("Title", "Body", NotificationSeverity.Info, NotificationKind.Generic);
        Assert.DoesNotContain("<actions>", genericXml, StringComparison.Ordinal);

        string outageXml = WinRtToastDispatcher.BuildSanitizedToastXml("Power Outage", "On battery", NotificationSeverity.Warning, NotificationKind.PowerOutage);
        Assert.Contains("arguments=\"open-popover\"", outageXml, StringComparison.Ordinal);
        Assert.Contains("arguments=\"mute-alarm\"", outageXml, StringComparison.Ordinal);

        string restoredXml = WinRtToastDispatcher.BuildSanitizedToastXml("AC Restored", "Online", NotificationSeverity.Info, NotificationKind.AcRestored);
        Assert.Contains("arguments=\"open-outages\"", restoredXml, StringComparison.Ordinal);
        Assert.Contains("arguments=\"dismiss\"", restoredXml, StringComparison.Ordinal);

        string lostXml = WinRtToastDispatcher.BuildSanitizedToastXml("Connection Lost", "Check USB", NotificationSeverity.Warning, NotificationKind.ConnectionLost);
        Assert.Contains("arguments=\"retry-usb\"", lostXml, StringComparison.Ordinal);
        Assert.Contains("arguments=\"open-settings\"", lostXml, StringComparison.Ordinal);
    }

    [Fact]
    public void WindowsNotificationPort_ForwardsToastActivated_ToNotificationActivated()
    {
        var toastSpy = new SpyToastDispatcher();
        var port = new WindowsNotificationPort(toastSpy, new FakeBalloonPort(), new InProcessTelemetryProbe());
        string? activatedArg = null;
        port.NotificationActivated += arg => activatedArg = arg;

        toastSpy.RaiseActivated("retry-usb");

        Assert.Equal("retry-usb", activatedArg);
    }

    [Fact]
    public void JsonUserSettingsStore_LegacyThreeFieldJson_LoadsWithSlice5ADefaults()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-legacy-settings-{Guid.NewGuid():N}");
        string settingsPath = Path.Combine(tempDir, "settings.json");

        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(
                settingsPath,
                """{"SelectedModel":"fx2200","IconMode":"short","ThemePreference":"dark"}""");

            var store = new JsonUserSettingsStore(settingsPath);
            UserSettings loaded = store.Load();

            Assert.Equal(UpsModelPreset.ForzaFx2200Lcd, loaded.SelectedModel);
            Assert.Equal(TrayIconMode.Short, loaded.IconMode);
            Assert.Equal(ThemePreference.Dark, loaded.ThemePreference);
            Assert.Equal(1500, loaded.PollingIntervalMs);
            Assert.True(loaded.AutoShutdownEnabled);
            Assert.Equal(20, loaded.CriticalBatteryPercent);
            Assert.Equal(0, loaded.PreShutdownWarningSeconds);
            Assert.False(loaded.StartWithWindows);
            Assert.False(loaded.AutoMuteOvernight);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData(50, 1, -10, 500, 5, 0)]
    [InlineData(99999, 95, 999, 30000, 40, 300)]
    public void JsonUserSettingsStore_OutOfRangeNumericSettings_ClampDeterministicallyOnLoadAndSave(
        int rawPollingMs,
        int rawCriticalPct,
        int rawWarningSeconds,
        int expectedPollingMs,
        int expectedCriticalPct,
        int expectedWarningSeconds)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-clamp-settings-{Guid.NewGuid():N}");
        string settingsPath = Path.Combine(tempDir, "settings.json");

        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(
                settingsPath,
                $$"""{"PollingIntervalMs":{{rawPollingMs}},"CriticalBatteryPercent":{{rawCriticalPct}},"PreShutdownWarningSeconds":{{rawWarningSeconds}}}""");

            var store = new JsonUserSettingsStore(settingsPath);
            UserSettings loadedFromJson = store.Load();
            Assert.Equal(expectedPollingMs, loadedFromJson.PollingIntervalMs);
            Assert.Equal(expectedCriticalPct, loadedFromJson.CriticalBatteryPercent);
            Assert.Equal(expectedWarningSeconds, loadedFromJson.PreShutdownWarningSeconds);

            store.Save(new UserSettings(
                PollingIntervalMs: rawPollingMs,
                CriticalBatteryPercent: rawCriticalPct,
                PreShutdownWarningSeconds: rawWarningSeconds));

            UserSettings loadedAfterSave = store.Load();
            Assert.Equal(expectedPollingMs, loadedAfterSave.PollingIntervalMs);
            Assert.Equal(expectedCriticalPct, loadedAfterSave.CriticalBatteryPercent);
            Assert.Equal(expectedWarningSeconds, loadedAfterSave.PreShutdownWarningSeconds);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task JsonUserSettingsStore_RoundTripsAllNineFields_AndConcurrentLoadSaveLeavesNoCorruptionOrTempFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-concurrent-settings-{Guid.NewGuid():N}");
        string settingsPath = Path.Combine(tempDir, "settings.json");
        var sink = new RecordingDiagnosticSink();

        try
        {
            var store = new JsonUserSettingsStore(settingsPath, sink);
            var expected = new UserSettings(
                SelectedModel: UpsModelPreset.ForzaFx2200Lcd,
                IconMode: TrayIconMode.Large,
                ThemePreference: ThemePreference.Light,
                PollingIntervalMs: 2500,
                AutoShutdownEnabled: false,
                CriticalBatteryPercent: 30,
                PreShutdownWarningSeconds: 45,
                StartWithWindows: true,
                AutoMuteOvernight: true);

            store.Save(expected);
            Assert.Equal(expected, store.Load());

            using var startGate = new ManualResetEventSlim(false);
            var workers = new List<Task>();
            for (int w = 0; w < 4; w++)
            {
                int workerId = w;
                workers.Add(Task.Run(() =>
                {
                    startGate.Wait();
                    for (int i = 0; i < 20; i++)
                    {
                        var candidate = expected with
                        {
                            PollingIntervalMs = 500 + ((workerId * 100 + i * 50) % 2000),
                            CriticalBatteryPercent = 10 + ((workerId + i) % 25),
                            AutoMuteOvernight = (i % 2) == 0
                        };
                        store.Save(candidate);
                        UserSettings readBack = store.Load();
                        Assert.InRange(readBack.PollingIntervalMs, 500, 30000);
                        Assert.InRange(readBack.CriticalBatteryPercent, 5, 40);
                    }
                }));
            }

            startGate.Set();
            await Task.WhenAll(workers);

            Assert.Equal(0, sink.Count);
            Assert.Empty(Directory.GetFiles(tempDir, "*.tmp"));
            UserSettings finalRead = store.Load();
            Assert.Equal(UpsModelPreset.ForzaFx2200Lcd, finalRead.SelectedModel);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void WindowsStartupRegistrationPort_IsolatedSubkey_EnablesQuotedPathDisablesAndRejectsInvalidEmptyPath()
    {
        string testSubKey = $@"Software\VoltTrayTests\{Guid.NewGuid():N}";
        var sink = new RecordingDiagnosticSink();

        try
        {
            var port = new WindowsStartupRegistrationPort(sink, subKeyPath: testSubKey, valueName: "VoltTrayTest");
            Assert.False(port.IsEnabled());

            const string sampleExePath = @"C:\Program Files\VoltTray\VoltTray.exe";
            Result enableResult = port.SetEnabled(true, sampleExePath);
            Assert.True(enableResult.IsSuccess);
            Assert.True(port.IsEnabled());

            using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(testSubKey, writable: false))
            {
                Assert.NotNull(key);
                Assert.Equal($"\"{sampleExePath}\"", key.GetValue("VoltTrayTest"));
            }

            Result disableResult = port.SetEnabled(false);
            Assert.True(disableResult.IsSuccess);
            Assert.False(port.IsEnabled());

            Result invalidPathResult = port.SetEnabled(true, "\"\"");
            Assert.True(invalidPathResult.IsFailure);
            Assert.Equal(ErrorCategory.Validation, invalidPathResult.Error?.Category);
            Assert.False(port.IsEnabled());
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(testSubKey, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void JsonUserSettingsStore_SingleFieldSaves_PreserveAllOtherEightFields()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-singlefield-{Guid.NewGuid():N}", "nested", "dir");
        string settingsPath = Path.Combine(tempDir, "settings.json");

        try
        {
            var store = new JsonUserSettingsStore(settingsPath);
            var baseline = new UserSettings(
                SelectedModel: UpsModelPreset.ForzaFx2200Lcd,
                IconMode: TrayIconMode.Large,
                ThemePreference: ThemePreference.Dark,
                PollingIntervalMs: 2500,
                AutoShutdownEnabled: false,
                CriticalBatteryPercent: 35,
                PreShutdownWarningSeconds: 120,
                StartWithWindows: true,
                AutoMuteOvernight: true);

            store.Save(baseline);

            store.SaveSelectedModel(UpsModelPreset.ForzaNt2401Pro);
            UserSettings afterModel = store.Load();
            Assert.Equal(baseline with { SelectedModel = UpsModelPreset.ForzaNt2401Pro }, afterModel);
            Assert.Equal(UpsModelPreset.ForzaNt2401Pro, store.LoadSelectedModel());

            store.SaveIconMode(TrayIconMode.Short);
            UserSettings afterIcon = store.Load();
            Assert.Equal(afterModel with { IconMode = TrayIconMode.Short }, afterIcon);
            Assert.Equal(TrayIconMode.Short, store.LoadIconMode());

            store.SaveThemePreference(ThemePreference.Light);
            UserSettings afterTheme = store.Load();
            Assert.Equal(afterIcon with { ThemePreference = ThemePreference.Light }, afterTheme);
            Assert.Equal(ThemePreference.Light, store.LoadThemePreference());
        }
        finally
        {
            string root = Path.GetFullPath(Path.Combine(tempDir, "..", ".."));
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("[1, 2, 3]")]
    [InlineData("""{"PollingIntervalMs":"not-an-int"}""")]
    [InlineData("""{"SelectedModel": """)]
    public void JsonUserSettingsStore_CorruptAndEdgePayloads_FallbackToDefaults(string payload)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-corrupt-{Guid.NewGuid():N}");
        string settingsPath = Path.Combine(tempDir, "settings.json");

        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(settingsPath, payload);
            var sink = new RecordingDiagnosticSink();
            var store = new JsonUserSettingsStore(settingsPath, sink);

            UserSettings loaded = store.Load();

            Assert.Equal(new UserSettings(), loaded);
            Assert.Null(store.LoadSelectedModel());
            Assert.Null(store.LoadIconMode());
            Assert.Equal(ThemePreference.Auto, store.LoadThemePreference());
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task JsonUserSettingsStore_ConcurrentMixedFullAndSingleFieldOps_NeverCorrupts()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-mixed-conc-{Guid.NewGuid():N}");
        string settingsPath = Path.Combine(tempDir, "settings.json");
        var sink = new RecordingDiagnosticSink();

        try
        {
            var store = new JsonUserSettingsStore(settingsPath, sink);
            store.Save(new UserSettings(
                SelectedModel: UpsModelPreset.ForzaFx2200Lcd,
                IconMode: TrayIconMode.Large,
                ThemePreference: ThemePreference.Dark,
                PollingIntervalMs: 3000,
                AutoShutdownEnabled: false,
                CriticalBatteryPercent: 25,
                PreShutdownWarningSeconds: 60,
                StartWithWindows: true,
                AutoMuteOvernight: true));

            using var gate = new ManualResetEventSlim(false);
            var tasks = new List<Task>();
            for (int w = 0; w < 6; w++)
            {
                int workerId = w;
                tasks.Add(Task.Run(() =>
                {
                    gate.Wait();
                    for (int i = 0; i < 30; i++)
                    {
                        switch ((workerId + i) % 4)
                        {
                            case 0:
                                store.SaveIconMode((i % 2) == 0 ? TrayIconMode.Large : TrayIconMode.Short);
                                break;
                            case 1:
                                store.SaveThemePreference((i % 2) == 0 ? ThemePreference.Dark : ThemePreference.Light);
                                break;
                            case 2:
                                store.SaveSelectedModel((i % 2) == 0 ? UpsModelPreset.ForzaNt2401Pro : UpsModelPreset.ForzaFx2200Lcd);
                                break;
                            default:
                                UserSettings current = store.Load();
                                store.Save(current with { PollingIntervalMs = 500 + (i * 100) });
                                break;
                        }

                        UserSettings snap = store.Load();
                        Assert.InRange(snap.PollingIntervalMs, 500, 30000);
                        Assert.InRange(snap.CriticalBatteryPercent, 5, 40);
                    }
                }));
            }

            gate.Set();
            await Task.WhenAll(tasks);

            Assert.Equal(0, sink.Count);
            Assert.Empty(Directory.GetFiles(tempDir, "*.tmp"));
            UserSettings finalSnap = store.Load();
            Assert.False(finalSnap.AutoShutdownEnabled);
            Assert.Equal(25, finalSnap.CriticalBatteryPercent);
            Assert.Equal(60, finalSnap.PreShutdownWarningSeconds);
            Assert.True(finalSnap.StartWithWindows);
            Assert.True(finalSnap.AutoMuteOvernight);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void WindowsStartupRegistrationPort_MissingKeyDisableAndQuotedSpacesPath_BehaveSafely()
    {
        string testSubKey = $@"Software\VoltTrayTests\{Guid.NewGuid():N}";
        var sink = new RecordingDiagnosticSink();

        try
        {
            var port = new WindowsStartupRegistrationPort(sink, subKeyPath: testSubKey, valueName: "VoltTrayTest");

            // Missing subkey: IsEnabled is false and SetEnabled(false) succeeds without creating subkey
            Assert.False(port.IsEnabled());
            Result disableMissingKey = port.SetEnabled(false);
            Assert.True(disableMissingKey.IsSuccess);
            Assert.Null(Registry.CurrentUser.OpenSubKey(testSubKey, writable: false));

            // Existing subkey with missing value: SetEnabled(false) succeeds without error
            using (Registry.CurrentUser.CreateSubKey(testSubKey, writable: true))
            {
            }
            Result disableMissingValue = port.SetEnabled(false);
            Assert.True(disableMissingValue.IsSuccess);
            Assert.False(port.IsEnabled());

            // Quoted path with spaces + surrounding whitespace should normalize cleanly to single quotes
            const string expectedPath = @"C:\Program Files (x86)\Volt Tray\VoltTray.exe";
            Result quotedResult = port.SetEnabled(true, $"  \"{expectedPath}\"  ");
            Assert.True(quotedResult.IsSuccess);
            Assert.True(port.IsEnabled());
            using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(testSubKey, writable: false))
            {
                Assert.NotNull(key);
                Assert.Equal($"\"{expectedPath}\"", key.GetValue("VoltTrayTest"));
            }

            Assert.Equal(0, sink.Count);
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(testSubKey, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void WindowsStartupRegistrationPort_WhitespaceExecutablePath_RejectsWithValidationFailure()
    {
        string testSubKey = $@"Software\VoltTrayTests\{Guid.NewGuid():N}";
        var sink = new RecordingDiagnosticSink();

        try
        {
            var port = new WindowsStartupRegistrationPort(sink, subKeyPath: testSubKey, valueName: "VoltTrayTest");

            Result whitespaceResult = port.SetEnabled(true, "   ");
            Assert.True(whitespaceResult.IsFailure);
            Assert.Equal(ErrorCategory.Validation, whitespaceResult.Error?.Category);
            Assert.False(port.IsEnabled());
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(testSubKey, throwOnMissingSubKey: false);
        }
    }

    private sealed class SpyToastDispatcher : INativeToastDispatcher
    {
        public event Action<string>? ToastActivated;
        public int Calls { get; private set; }
        public Exception? ExceptionToThrow { get; set; }

        public void ShowToast(string title, string message, NotificationSeverity severity, NotificationKind kind = NotificationKind.Generic)
        {
            Calls++;
            if (ExceptionToThrow != null)
            {
                throw ExceptionToThrow;
            }
        }

        public void RaiseActivated(string argument) => ToastActivated?.Invoke(argument);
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
