using VoltTray.Core.Diagnostics;
using VoltTray.Core.Events;
using VoltTray.Core.Telemetry;
using VoltTray.Core.Updates;
using VoltTray.Infrastructure.Settings;
using VoltTray.Infrastructure.Updates;
using VoltTray.Shared;
using VoltTray.Subscribers;
using VoltTray.UI.Models;
using VoltTray.UI.Settings;
using VoltTray.UI.TaskbarPill;
using VoltTray.UI.Tray;

namespace VoltTray.Tests;

public sealed class UpdateServiceTests
{
    [Fact]
    public void UpdateVersionComparer_ComparesSemVerAndPreReleaseLabelsAccurately()
    {
        Assert.True(UpdateVersionComparer.IsNewer("1.1.0", "1.0.0"));
        Assert.True(UpdateVersionComparer.IsNewer("v1.1.0", "1.1.0-beta.1"));
        Assert.True(UpdateVersionComparer.IsNewer("1.1.0-beta.2", "1.1.0-beta.1"));
        Assert.False(UpdateVersionComparer.IsNewer("1.0.0", "v1.0.0"));
        Assert.False(UpdateVersionComparer.IsNewer("1.0.0-beta.1", "1.0.0"));
        Assert.Equal(0, UpdateVersionComparer.Compare("v1.2.3", "1.2.3"));
    }

    [Fact]
    public void JsonUserSettingsStore_RoundTripsAutoCheckUpdatesAndUpdateChannel_WithExpectedDefaults()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-updates-settings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string settingsPath = Path.Combine(tempDir, "settings.json");

        try
        {
            var store = new JsonUserSettingsStore(settingsPath);
            UserSettings defaults = store.Load();
            Assert.True(defaults.AutoCheckUpdates);
            Assert.Equal(UpdateChannel.Stable, defaults.UpdateChannel);

            store.Save(defaults with { AutoCheckUpdates = false, UpdateChannel = UpdateChannel.Beta });
            UserSettings reloaded = store.Load();
            Assert.False(reloaded.AutoCheckUpdates);
            Assert.Equal(UpdateChannel.Beta, reloaded.UpdateChannel);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task VelopackAppUpdateService_OutsideInstalledPackage_ReportsUnsupportedEnvironmentGracefully()
    {
        using var service = new VelopackAppUpdateService();
        Result<AppUpdateState> checkResult = await service.CheckForUpdatesAsync(UpdateChannel.Stable);

        Assert.True(checkResult.IsSuccess);
        Assert.NotNull(checkResult.Value);
        Assert.Equal(AppUpdateStatus.UnsupportedEnvironment, checkResult.Value.Status);
        Assert.Equal(AppUpdateStatus.UnsupportedEnvironment, service.CurrentState.Status);

        Result<AppUpdateState> downloadResult = await service.DownloadUpdateAsync();
        Assert.False(downloadResult.IsSuccess);

        Result applyResult = service.ApplyAndRestart();
        Assert.False(applyResult.IsSuccess);
    }

    [Fact]
    public async Task UpdateCheckScheduler_RespectsAutoCheckSetting_AndPublishesStatusEvents()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-scheduler-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string settingsPath = Path.Combine(tempDir, "settings.json");

        try
        {
            var store = new JsonUserSettingsStore(settingsPath);
            store.Save(new UserSettings(AutoCheckUpdates: false, UpdateChannel: UpdateChannel.Beta));

            var fakeUpdateService = new FakeAppUpdateService();
            var eventBus = new InProcessEventBus(new NoOpExecutionBoundary());
            var published = new List<AppUpdateStatusChanged>();
            using IDisposable sub = eventBus.Subscribe<AppUpdateStatusChanged>(e => published.Add(e));

            using (var disabledScheduler = new UpdateCheckScheduler(
                fakeUpdateService,
                store,
                eventBus,
                startupDelay: TimeSpan.FromMilliseconds(15),
                checkInterval: TimeSpan.FromHours(1)))
            {
                await Task.Delay(60);
                Assert.Equal(0, fakeUpdateService.CheckCount);
            }

            store.Save(new UserSettings(AutoCheckUpdates: true, UpdateChannel: UpdateChannel.Beta));
            using (var enabledScheduler = new UpdateCheckScheduler(
                fakeUpdateService,
                store,
                eventBus,
                startupDelay: TimeSpan.FromMilliseconds(15),
                checkInterval: TimeSpan.FromHours(1)))
            {
                await Task.Delay(80);
                Assert.True(fakeUpdateService.CheckCount >= 1);
                Assert.Equal(UpdateChannel.Beta, fakeUpdateService.LastChannel);
                Assert.NotEmpty(published);
                Assert.Equal(AppUpdateStatus.UpToDate, published[^1].State.Status);
            }
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void InnoMigrationHelper_WhenNoUninstallerExists_ReturnsFalseWithoutThrowing()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"volttray-inno-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            Assert.False(InnoMigrationHelper.TryUninstallLegacyInnoSetup([tempDir]));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void UpdateBadgePainter_PaintsTopRightIndicator_InTrayIconAndTaskbarPill()
    {
        using var rasterizer = new TrayIconRasterizer();
        UpsOperationalState defaultState = UpsTelemetry.CreateDefault().State;
        foreach (int size in new[] { 16, 20, 24, 32 })
        {
            uint[] withoutBadge = rasterizer.RenderArgbPixels(defaultState, 85, size, isLightTaskbar: false, hasUpdateAvailable: false);
            uint[] withBadge = rasterizer.RenderArgbPixels(defaultState, 85, size, isLightTaskbar: false, hasUpdateAvailable: true);
            Assert.True(CountTopRightDiffPixels(withoutBadge, withBadge, size, size) > 0);
        }

        using var pillRenderer = new TaskbarPillSurfaceRenderer(rasterizer);
        UpsTelemetry telemetry = UpsTelemetry.CreateDefault() with { BatteryPercentage = 85 };
        foreach (int dpi in new[] { 96, 144 })
        {
            double scale = dpi / 96.0;
            int width = (int)Math.Round(80 * scale);
            int height = (int)Math.Round(34 * scale);
            uint[] withoutBadge = pillRenderer.RenderArgbPixels(telemetry, width, height, isLightTaskbar: false, dpi: dpi, hasUpdateAvailable: false);
            uint[] withBadge = pillRenderer.RenderArgbPixels(telemetry, width, height, isLightTaskbar: false, dpi: dpi, hasUpdateAvailable: true);
            Assert.True(CountTopRightDiffPixels(withoutBadge, withBadge, width, height) > 0);
        }
    }

    [Fact]
    public void TooltipMessage_WithAvailableUpdateVersion_AppendsSuffixAndRespects127CharLimit()
    {
        UpsTelemetry telemetry = UpsTelemetry.CreateDefault() with
        {
            InputVoltageAc = 120.0,
            OutputVoltageAc = 120.0,
            BatteryPercentage = 92,
            BatteryVoltageDc = 27.10
        };

        string baseline = TooltipMessage.FromTelemetry(telemetry, TrayIconMode.Large).Format();
        Assert.DoesNotContain("Update", baseline, StringComparison.Ordinal);

        string withUpdate = TooltipMessage.FromTelemetry(telemetry, TrayIconMode.Large, "v1.2.0").Format();
        Assert.Contains("Update v1.2.0 available", withUpdate, StringComparison.Ordinal);

        UpsTelemetry longLabelTelemetry = telemetry with
        {
            BankSpec = telemetry.BankSpec with { Label = new string('X', 110) }
        };
        string truncated = TooltipMessage.FromTelemetry(longLabelTelemetry, TrayIconMode.Large, "1.2.0").Format();
        Assert.True(truncated.Length <= ApplicationDefaults.MaxTooltipLength);
    }

    [Fact]
    public async Task SettingsViewModel_UpdatesCardCommands_SaveResetAndDisposeUnsubscribe()
    {
        var fakeUpdateService = new FakeAppUpdateService
        {
            SimulatedRelease = new AppUpdateReleaseInfo("1.2.0", UpdateChannel.Beta)
        };
        UserSettings? saved = null;
        var context = new SettingsRequestContext(
            CurrentSettings: new UserSettings(),
            ActiveRuntimeModel: UpsModelPreset.ForzaNt2401Pro,
            ActiveTheme: UITheme.Dark,
            ApplyAndPersistSettings: candidate =>
            {
                saved = candidate;
                return Result<UserSettings>.Success(candidate);
            },
            UpdateService: fakeUpdateService);

        using var vm = new SettingsViewModel(context);
        Assert.Equal(1, fakeUpdateService.SubscriberCount);
        Assert.True(vm.AnchorPillNextToClock);
        Assert.True(vm.AutoCheckUpdates);
        Assert.Equal(UpdateChannel.Stable, vm.UpdateChannel);

        vm.AnchorPillNextToClock = false;
        vm.AutoCheckUpdates = false;
        vm.UpdateChannel = UpdateChannel.Beta;

        await vm.CheckForUpdatesCommand.ExecuteAsync(null);
        Assert.True(vm.CanDownloadUpdate);
        Assert.False(vm.CanApplyUpdate);

        await vm.DownloadUpdateCommand.ExecuteAsync(null);
        Assert.True(vm.CanApplyUpdate);
        Assert.Equal(100, vm.UpdateProgressPercent);

        vm.ApplyUpdateCommand.Execute(null);
        Assert.True(fakeUpdateService.ApplyCalled);

        vm.SaveCommand.Execute(null);
        Assert.NotNull(saved);
        Assert.False(saved.AnchorPillNextToClock);
        Assert.False(saved.AutoCheckUpdates);
        Assert.Equal(UpdateChannel.Beta, saved.UpdateChannel);

        vm.ResetDefaultsCommand.Execute(null);
        Assert.True(vm.AnchorPillNextToClock);
        Assert.True(vm.AutoCheckUpdates);
        Assert.Equal(UpdateChannel.Stable, vm.UpdateChannel);

        vm.Dispose();
        Assert.Equal(0, fakeUpdateService.SubscriberCount);
    }

    private static int CountTopRightDiffPixels(uint[] before, uint[] after, int width, int height)
    {
        int diff = 0;
        for (int y = 0; y < height / 2; y++)
        {
            for (int x = width / 2; x < width; x++)
            {
                int idx = (y * width) + x;
                if (before[idx] != after[idx])
                {
                    diff++;
                }
            }
        }

        return diff;
    }

    private sealed class FakeAppUpdateService : IAppUpdateService
    {
        private event Action<AppUpdateState>? _stateChanged;

        public int CheckCount { get; private set; }
        public bool ApplyCalled { get; private set; }
        public int SubscriberCount { get; private set; }
        public UpdateChannel? LastChannel { get; private set; }
        public AppUpdateReleaseInfo? SimulatedRelease { get; set; }
        public AppUpdateState CurrentState { get; private set; } = new(AppUpdateStatus.Idle, "1.0.0");

        public event Action<AppUpdateState>? StateChanged
        {
            add
            {
                _stateChanged += value;
                SubscriberCount++;
            }
            remove
            {
                _stateChanged -= value;
                SubscriberCount = Math.Max(0, SubscriberCount - 1);
            }
        }

        public Task<Result<AppUpdateState>> CheckForUpdatesAsync(
            UpdateChannel channel,
            CancellationToken cancellationToken = default)
        {
            CheckCount++;
            LastChannel = channel;
            CurrentState = SimulatedRelease is not null
                ? new AppUpdateState(AppUpdateStatus.UpdateAvailable, "1.0.0", AvailableRelease: SimulatedRelease, LastCheckedAt: DateTimeOffset.UtcNow)
                : new AppUpdateState(AppUpdateStatus.UpToDate, "1.0.0", LastCheckedAt: DateTimeOffset.UtcNow);
            _stateChanged?.Invoke(CurrentState);
            return Task.FromResult(Result<AppUpdateState>.Success(CurrentState));
        }

        public Task<Result<AppUpdateState>> DownloadUpdateAsync(CancellationToken cancellationToken = default)
        {
            CurrentState = new AppUpdateState(AppUpdateStatus.Downloading, "1.0.0", AvailableRelease: SimulatedRelease, DownloadProgressPercent: 50);
            _stateChanged?.Invoke(CurrentState);
            CurrentState = new AppUpdateState(AppUpdateStatus.ReadyToInstall, "1.0.0", AvailableRelease: SimulatedRelease, DownloadProgressPercent: 100);
            _stateChanged?.Invoke(CurrentState);
            return Task.FromResult(Result<AppUpdateState>.Success(CurrentState));
        }

        public Result ApplyAndRestart()
        {
            ApplyCalled = true;
            return Result.Success();
        }

        public void Dispose() { }
    }

    private sealed class NoOpExecutionBoundary : IExecutionBoundary
    {
        public Result Execute(Action action, string operationName)
        {
            action();
            return Result.Success();
        }

        public async Task<Result<T>> ExecuteAsync<T>(
            Func<CancellationToken, Task<T>> operation,
            string operationName,
            CancellationToken cancellationToken = default)
        {
            return Result<T>.Success(await operation(cancellationToken));
        }
    }
}
