using VoltTray.Core.Diagnostics;
using VoltTray.Core.Telemetry;
using VoltTray.Shared;

namespace VoltTray.Hosting;

internal sealed class CliParseState
{
    public bool IsInspectMode { get; set; }
    public bool IsSimulation { get; set; }
    public bool IsDryRun { get; set; }
    public bool EnableTaskbarPill { get; set; }
    public int PollingIntervalMs { get; set; } = ApplicationDefaults.DefaultPollingIntervalMs;
    public bool HasExplicitInterval { get; set; }
    public UpsModelPreset? SelectedModel { get; set; }
    public TrayIconMode? SelectedIconMode { get; set; }
    public bool IncludeAllHidDevices { get; set; }
    public UpsDiagnosticInquiry Inquiry { get; set; } = UpsDiagnosticInquiry.QuickStatus;
    public string? ExportPath { get; set; }
    public string? MutexName { get; set; }
    public string? FirstTrayOnlyFlag { get; private set; }
    public string? FirstInspectOnlyFlag { get; private set; }

    public void RecordScopeFlag(CliOptionScope scope, string flag)
    {
        if (scope == CliOptionScope.TrayOnly)
        {
            FirstTrayOnlyFlag ??= flag;
        }
        else if (scope == CliOptionScope.InspectOnly)
        {
            FirstInspectOnlyFlag ??= flag;
        }
    }
}
