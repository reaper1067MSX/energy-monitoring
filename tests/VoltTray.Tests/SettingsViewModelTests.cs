using System.Globalization;
using VoltTray.Core.Telemetry;
using VoltTray.Shared;
using VoltTray.UI.Models;
using VoltTray.UI.Settings;

namespace VoltTray.Tests;

public class SettingsViewModelTests
{
    [Fact]
    public void Win32ShellLinkLauncher_AcceptsMsSettingsAndRejectsArbitrarySchemes()
    {
        string? launchedUri = null;
        var launcher = new Win32ShellLinkLauncher(processStarter: uri => launchedUri = uri);

        Result valid = launcher.Launch("ms-settings:taskbar");
        Result httpRejected = launcher.Launch("https://example.com");
        Result fileRejected = launcher.Launch("file:///C:/Windows/win.ini");
        Result emptyRejected = launcher.Launch(string.Empty);

        Assert.True(valid.IsSuccess);
        Assert.Equal("ms-settings:taskbar", launchedUri);
        Assert.True(httpRejected.IsFailure);
        Assert.True(fileRejected.IsFailure);
        Assert.True(emptyRejected.IsFailure);
    }

    [Fact]
    public void SettingsViewModel_OpenTaskbarSettingsCommand_InvokesLauncherWithMsSettingsTaskbar()
    {
        string? capturedUri = null;
        var launcher = new FakeShellLinkLauncher(uri =>
        {
            capturedUri = uri;
            return Result.Success();
        });
        var vm = new SettingsViewModel(CreateContext(), launcher);

        vm.OpenTaskbarSettingsCommand.Execute(null);

        Assert.Equal("ms-settings:taskbar", capturedUri);
    }

    [Fact]
    public void SettingsViewModel_ChangingModelDisplaysPersistentRestartNotice_WithoutClosingBeforeSave()
    {
        UserSettings saved = new(SelectedModel: UpsModelPreset.ForzaNt2401Pro);
        var context = CreateContext(
            currentSettings: saved,
            activeRuntimeModel: UpsModelPreset.ForzaNt2401Pro,
            applyAndPersist: candidate =>
            {
                saved = candidate;
                return Result<UserSettings>.Success(candidate);
            });

        var vm = new SettingsViewModel(context);
        Assert.False(vm.IsRestartRequiredNoticeVisible);

        vm.SelectedModel = UpsModelPreset.ForzaFx2200Lcd;
        Assert.True(vm.IsRestartRequiredNoticeVisible);

        int closeCalls = 0;
        vm.CloseRequested += () => closeCalls++;
        vm.SaveCommand.Execute(null);

        Assert.Equal(1, closeCalls);
        Assert.Equal(UpsModelPreset.ForzaFx2200Lcd, saved.SelectedModel);

        // Reopening SettingsWindow before process restart still shows restart-required notice.
        var reopenedVm = new SettingsViewModel(CreateContext(
            currentSettings: saved,
            activeRuntimeModel: UpsModelPreset.ForzaNt2401Pro));
        Assert.True(reopenedVm.IsRestartRequiredNoticeVisible);
    }

    [Fact]
    public void SettingsViewModel_SubSecond500MsPolling_RoundTripsWithoutTruncation_AndClampsBounds()
    {
        UserSettings? persisted = null;
        var vm = new SettingsViewModel(CreateContext(
            currentSettings: new UserSettings(PollingIntervalMs: 500),
            applyAndPersist: candidate =>
            {
                persisted = candidate;
                return Result<UserSettings>.Success(candidate);
            }));

        Assert.Equal(0.5, vm.PollingIntervalSeconds, precision: 3);

        vm.SaveCommand.Execute(null);
        Assert.NotNull(persisted);
        Assert.Equal(500, persisted.PollingIntervalMs);

        vm.PollingIntervalSeconds = 0.1;
        vm.CriticalBatteryPercent = 99;
        vm.PreShutdownWarningSeconds = 999;
        vm.SaveCommand.Execute(null);

        Assert.Equal(500, persisted.PollingIntervalMs);
        Assert.Equal(40, persisted.CriticalBatteryPercent);
        Assert.Equal(300, persisted.PreShutdownWarningSeconds);
    }

    [Fact]
    public void SettingsViewModel_PersistFailure_SurfacesInlineError_RevertsStartup_AndStaysOpen()
    {
        var vm = new SettingsViewModel(CreateContext(
            currentSettings: new UserSettings(StartWithWindows: false),
            applyAndPersist: _ => Result<UserSettings>.Failure(
                new DomainError("startup.denied", "Registry access denied", ErrorCategory.UnexpectedSystem))));

        int closeCalls = 0;
        vm.CloseRequested += () => closeCalls++;
        vm.StartWithWindows = true;

        vm.SaveCommand.Execute(null);

        Assert.Equal(0, closeCalls);
        Assert.True(vm.HasError);
        Assert.Equal("Registry access denied", vm.ErrorMessage);
        Assert.False(vm.StartWithWindows);
    }

    [Fact]
    public async Task SettingsViewModel_ResetDefaultsAndTestConnection_WorkCleanly()
    {
        var vm = new SettingsViewModel(CreateContext(
            currentSettings: new UserSettings(
                PollingIntervalMs: 5000,
                AutoShutdownEnabled: false,
                CriticalBatteryPercent: 35,
                AutoMuteOvernight: true),
            testConnectionAsync: _ => Task.FromResult(Result<string>.Success("Connected: 120V AC · 100%"))));

        vm.ResetDefaultsCommand.Execute(null);
        Assert.Equal(1.5, vm.PollingIntervalSeconds, precision: 3);
        Assert.True(vm.AutoShutdownEnabled);
        Assert.Equal(20, vm.CriticalBatteryPercent);
        Assert.False(vm.AutoMuteOvernight);

        await vm.TestConnectionCommand.ExecuteAsync(null);
        Assert.True(vm.HasConnectionTestMessage);
        Assert.Equal("Connected: 120V AC · 100%", vm.ConnectionTestMessage);
        Assert.False(vm.HasError);
    }

    private static SettingsRequestContext CreateContext(
        UserSettings? currentSettings = null,
        UpsModelPreset activeRuntimeModel = UpsModelPreset.ForzaNt2401Pro,
        Func<UserSettings, Result<UserSettings>>? applyAndPersist = null,
        Func<CancellationToken, Task<Result<string>>>? testConnectionAsync = null)
    {
        return new SettingsRequestContext(
            CurrentSettings: currentSettings ?? new UserSettings(),
            ActiveRuntimeModel: activeRuntimeModel,
            ActiveTheme: UITheme.Dark,
            ApplyAndPersistSettings: applyAndPersist ?? (settings => Result<UserSettings>.Success(settings)),
            TestConnectionAsync: testConnectionAsync,
            Culture: CultureInfo.GetCultureInfo("en-US"));
    }

    private sealed class FakeShellLinkLauncher(Func<string, Result> handler) : IShellLinkLauncher
    {
        public Result Launch(string uri) => handler(uri);
    }
}
