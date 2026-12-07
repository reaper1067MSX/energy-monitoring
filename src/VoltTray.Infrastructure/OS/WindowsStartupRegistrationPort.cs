using System.Security;
using Microsoft.Win32;
using VoltTray.Core.Diagnostics;
using VoltTray.Core.Safety;
using VoltTray.Infrastructure.Settings;
using VoltTray.Shared;

namespace VoltTray.Infrastructure.OS;

internal sealed class WindowsStartupRegistrationPort : IStartupRegistrationPort
{
    private readonly ITelemetryDiagnosticSink? _diagnosticSink;
    private readonly string _subKeyPath;
    private readonly string _valueName;

    public WindowsStartupRegistrationPort(
        ITelemetryDiagnosticSink? diagnosticSink = null,
        string? subKeyPath = null,
        string? valueName = null)
    {
        _diagnosticSink = diagnosticSink;
        _subKeyPath = string.IsNullOrWhiteSpace(subKeyPath)
            ? SettingsConstants.RunRegistryPath
            : subKeyPath;
        _valueName = string.IsNullOrWhiteSpace(valueName)
            ? SettingsConstants.RunValueName
            : valueName;
    }

    public bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(_subKeyPath, writable: false);
            return key?.GetValue(_valueName) is string value && !string.IsNullOrWhiteSpace(value);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            _diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"{SettingsConstants.StartupReadFailureDiagnosticPrefix}{ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    public Result SetEnabled(bool enabled, string? executablePath = null)
    {
        try
        {
            if (enabled)
            {
                string? rawPath = executablePath ?? Environment.ProcessPath;
                string? resolvedPath = rawPath?.Trim().Trim('"').Trim();

                if (string.IsNullOrWhiteSpace(resolvedPath))
                {
                    return Result.Failure(new DomainError(
                        SettingsConstants.StartupValidationErrorCode,
                        SettingsConstants.StartupInvalidPathMessage,
                        ErrorCategory.Validation));
                }

                using RegistryKey key = Registry.CurrentUser.CreateSubKey(_subKeyPath, writable: true);
                key.SetValue(_valueName, $"\"{resolvedPath}\"", RegistryValueKind.String);
                return Result.Success();
            }

            using RegistryKey? existingKey = Registry.CurrentUser.OpenSubKey(_subKeyPath, writable: true);
            existingKey?.DeleteValue(_valueName, throwOnMissingValue: false);
            return Result.Success();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            _diagnosticSink?.Record(
                ReadOnlySpan<byte>.Empty,
                null,
                null,
                $"{SettingsConstants.StartupFailureDiagnosticPrefix}{ex.GetType().Name}: {ex.Message}");
            return Result.Failure(new DomainError(
                SettingsConstants.StartupRegistrationErrorCode,
                $"{SettingsConstants.StartupFailureDiagnosticPrefix}{ex.Message}",
                ErrorCategory.UnexpectedSystem));
        }
    }
}
