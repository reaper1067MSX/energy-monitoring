using Microsoft.Extensions.DependencyInjection;
using VoltTray.Core.Diagnostics;
using VoltTray.Core.History;
using VoltTray.Core.Safety;
using VoltTray.Core.Telemetry;
using VoltTray.Core.Updates;
using VoltTray.Infrastructure.Diagnostics;
using VoltTray.Infrastructure.History;
using VoltTray.Infrastructure.OS;
using VoltTray.Infrastructure.Settings;
using VoltTray.Infrastructure.Updates;

namespace VoltTray.Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddVoltTrayInfrastructure(
        this IServiceCollection services,
        Func<IUpsDevicePort> rawPortFactory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(rawPortFactory);

        services.AddSingleton<InProcessTelemetryProbe>();
        services.AddSingleton<ITelemetryDiagnosticSink>(sp => sp.GetRequiredService<InProcessTelemetryProbe>());
        services.AddSingleton<IExecutionBoundary>(sp => new SafeExecutionMiddleware(sp.GetRequiredService<InProcessTelemetryProbe>()));
        services.AddSingleton<IUpsDevicePort>(sp => new DiagnosticUpsPortDecorator(
            rawPortFactory(),
            sp.GetRequiredService<InProcessTelemetryProbe>()));
        services.AddSingleton<ISafetyShutdownPort, WindowsShutdownPort>();
        services.AddSingleton<INativeToastDispatcher, WinRtToastDispatcher>();
        services.AddSingleton<INotificationPort>(sp => new WindowsNotificationPort(
            sp.GetRequiredService<INativeToastDispatcher>(),
            sp.GetService<ITrayBalloonPort>(),
            sp.GetService<ITelemetryDiagnosticSink>()));
        services.AddSingleton<IUserSettingsStore>(sp => new JsonUserSettingsStore(
            diagnosticSink: sp.GetService<ITelemetryDiagnosticSink>()));
        services.AddSingleton<IStartupRegistrationPort>(sp => new WindowsStartupRegistrationPort(
            sp.GetService<ITelemetryDiagnosticSink>()));
        services.AddSingleton<ITelemetryHistoryStore>(_ => new SqliteTelemetryHistoryStore());
        services.AddSingleton<ITelemetryHistoryTracker, TelemetryHistoryTracker>();
        services.AddSingleton<IAppUpdateService, VelopackAppUpdateService>();

        return services;
    }
}
