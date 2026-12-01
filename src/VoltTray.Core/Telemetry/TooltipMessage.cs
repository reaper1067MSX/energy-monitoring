using System.Globalization;

namespace VoltTray.Core.Telemetry;

/// <summary>
/// UI-agnostic value object representing the structured telemetry payload displayed in a tooltip.
/// </summary>
public readonly record struct TooltipMessage(
    string? DeviceLabel,
    double InputVoltageAc,
    double OutputVoltageAc,
    int BatteryPercentage)
{
    public static TooltipMessage FromTelemetry(UpsTelemetry telemetry)
    {
        ArgumentNullException.ThrowIfNull(telemetry);

        return new TooltipMessage(
            telemetry.BankSpec.Label,
            telemetry.InputVoltageAc,
            telemetry.OutputVoltageAc,
            Math.Clamp(telemetry.BatteryPercentage, 0, 100));
    }

    public string Format()
    {
        string metrics = string.Create(
            CultureInfo.InvariantCulture,
            $"In {InputVoltageAc:F1}V · Out {OutputVoltageAc:F1}V · Bat {Math.Clamp(BatteryPercentage, 0, 100)}%");

        return string.IsNullOrWhiteSpace(DeviceLabel)
            ? metrics
            : $"{DeviceLabel.Trim()} · {metrics}";
    }
}
