using VoltTray.Core.Events;
using VoltTray.Core.Telemetry;
using VoltTray.Core.Updates;
using VoltTray.Hosting;

namespace VoltTray.Subscribers;

/// <summary>
/// Periodically checks for application updates in the background and forwards
/// <see cref="IAppUpdateService.StateChanged"/> transitions onto <see cref="IEventBus"/>.
/// </summary>
internal sealed class UpdateCheckScheduler : IDisposable
{
    private readonly IAppUpdateService _updateService;
    private readonly IUserSettingsStore _settingsStore;
    private readonly IEventBus _eventBus;
    private readonly TimeSpan _startupDelay;
    private readonly TimeSpan _checkInterval;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loopTask;
    private bool _isDisposed;

    public UpdateCheckScheduler(
        IAppUpdateService updateService,
        IUserSettingsStore settingsStore,
        IEventBus eventBus,
        TimeSpan? startupDelay = null,
        TimeSpan? checkInterval = null)
    {
        _updateService = updateService ?? throw new ArgumentNullException(nameof(updateService));
        _settingsStore = settingsStore ?? throw new ArgumentNullException(nameof(settingsStore));
        _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        _startupDelay = startupDelay ?? TimeSpan.FromMilliseconds(HostConstants.UpdateStartupCheckDelayMs);
        _checkInterval = checkInterval ?? TimeSpan.FromHours(HostConstants.UpdateCheckIntervalHours);

        _updateService.StateChanged += HandleUpdateStateChanged;
        _loopTask = Task.Run(() => RunLoopAsync(_cts.Token));
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _updateService.StateChanged -= HandleUpdateStateChanged;
        _cts.Cancel();

        try
        {
            _loopTask.Wait(HostConstants.PollingStopTimeoutMs);
        }
        catch (AggregateException)
        {
        }
        catch (ObjectDisposedException)
        {
        }

        _cts.Dispose();
    }

    private void HandleUpdateStateChanged(AppUpdateState state)
    {
        if (_isDisposed)
        {
            return;
        }

        _eventBus.Publish(new AppUpdateStatusChanged(state, DateTimeOffset.UtcNow));
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (_startupDelay > TimeSpan.Zero)
            {
                await Task.Delay(_startupDelay, cancellationToken).ConfigureAwait(false);
            }

            await CheckIfEnabledAsync(cancellationToken).ConfigureAwait(false);

            using var timer = new PeriodicTimer(_checkInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await CheckIfEnabledAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task CheckIfEnabledAsync(CancellationToken cancellationToken)
    {
        UserSettings settings = _settingsStore.Load();
        if (!settings.AutoCheckUpdates)
        {
            return;
        }

        await _updateService.CheckForUpdatesAsync(settings.UpdateChannel, cancellationToken).ConfigureAwait(false);
    }
}
