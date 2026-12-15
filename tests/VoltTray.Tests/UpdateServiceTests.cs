using VoltTray.Core.Diagnostics;
using VoltTray.Core.Events;
using VoltTray.Core.Telemetry;
using VoltTray.Core.Updates;
using VoltTray.Infrastructure.Settings;
using VoltTray.Infrastructure.Updates;
using VoltTray.Shared;
using VoltTray.Subscribers;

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

    private sealed class FakeAppUpdateService : IAppUpdateService
    {
        public int CheckCount { get; private set; }
        public UpdateChannel? LastChannel { get; private set; }
        public AppUpdateState CurrentState { get; private set; } = new(AppUpdateStatus.Idle, "1.0.0");
        public event Action<AppUpdateState>? StateChanged;

        public Task<Result<AppUpdateState>> CheckForUpdatesAsync(
            UpdateChannel channel,
            CancellationToken cancellationToken = default)
        {
            CheckCount++;
            LastChannel = channel;
            CurrentState = new AppUpdateState(AppUpdateStatus.UpToDate, "1.0.0", LastCheckedAt: DateTimeOffset.UtcNow);
            StateChanged?.Invoke(CurrentState);
            return Task.FromResult(Result<AppUpdateState>.Success(CurrentState));
        }

        public Task<Result<AppUpdateState>> DownloadUpdateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<AppUpdateState>.Success(CurrentState));

        public Result ApplyAndRestart() => Result.Success();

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
