using System.ComponentModel;
using System.Diagnostics;
using VoltTray.Core.Diagnostics;
using VoltTray.Shared;

namespace VoltTray.UI.Settings;

internal sealed class Win32ShellLinkLauncher : IShellLinkLauncher
{
    private readonly ITelemetryDiagnosticSink? _diagnosticSink;
    private readonly Action<string>? _processStarter;

    public Win32ShellLinkLauncher(
        ITelemetryDiagnosticSink? diagnosticSink = null,
        Action<string>? processStarter = null)
    {
        _diagnosticSink = diagnosticSink;
        _processStarter = processStarter;
    }

    public Result Launch(string uri)
    {
        if (string.IsNullOrWhiteSpace(uri)
            || !Uri.TryCreate(uri, UriKind.Absolute, out Uri? parsed)
            || !parsed.Scheme.Equals(SettingsUiConstants.MsSettingsScheme, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(new DomainError(
                SettingsUiConstants.InvalidUriErrorCode,
                "Only ms-settings: URIs are permitted.",
                ErrorCategory.Validation));
        }

        try
        {
            if (_processStarter is not null)
            {
                _processStarter(parsed.AbsoluteUri);
            }
            else
            {
                using Process? process = Process.Start(new ProcessStartInfo(parsed.AbsoluteUri)
                {
                    UseShellExecute = true
                });
            }

            return Result.Success();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            _diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"Win32ShellLinkLauncher.Launch({parsed.AbsoluteUri}) failed: {ex.GetType().Name}: {ex.Message}");

            return Result.Failure(new DomainError(
                SettingsUiConstants.ShellLaunchErrorCode,
                ex.Message,
                ErrorCategory.UnexpectedSystem));
        }
    }
}
