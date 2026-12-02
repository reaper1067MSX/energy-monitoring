using VoltTray.Core.Battery;
using VoltTray.Core.History;
using VoltTray.Core.Telemetry;
using VoltTray.Poc.Shared.Telemetry;
using CoreHistorySnapshot = VoltTray.Core.History.TelemetryHistorySnapshot;
using CoreDailySummary = VoltTray.Core.History.DailyTelemetrySummary;
using CoreOutageEvent = VoltTray.Core.History.PowerOutageEvent;
using CoreOperationalState = VoltTray.Core.Telemetry.UpsOperationalState;
using SharedHistorySnapshot = VoltTray.Poc.Shared.Telemetry.TelemetryHistorySnapshot;
using SharedOperationalState = VoltTray.Poc.Shared.Telemetry.UpsOperationalState;

namespace VoltTray.Poc.Baseline.Adapters;

internal static class TelemetryBaselineMapper
{
    public static UpsTelemetry ToCoreTelemetry(UpsTelemetrySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var coreState = (CoreOperationalState)(int)snapshot.State;
        var bankSpec = new BatteryBankSpec(
            SeriesBatteryCount: snapshot.SeriesBatteryCount,
            NominalVoltageDc: snapshot.NominalBatteryVoltageDc,
            RatedCapacityAh: snapshot.RatedCapacityAh,
            Label: snapshot.ModelName);

        var powerStatus = new PowerStatus(
            IsOnBattery: snapshot.State is SharedOperationalState.OnBattery or SharedOperationalState.BatteryLow,
            IsBatteryLow: snapshot.State == SharedOperationalState.BatteryLow,
            IsAvrActive: snapshot.State == SharedOperationalState.ChargingAvr,
            IsFault: snapshot.State == SharedOperationalState.Fault,
            IsLineInteractive: true,
            IsSelfTestActive: snapshot.IsTestInProgress,
            IsShutdownActive: false,
            IsBeeperActive: !snapshot.IsBeeperMuted);

        return new UpsTelemetry(
            InputVoltageAc: snapshot.InputVoltageAc,
            FaultReferenceVoltageAc: snapshot.FaultReferenceVoltageAc,
            OutputVoltageAc: snapshot.OutputVoltageAc,
            LoadPercentage: snapshot.LoadPercentage,
            ActiveLoadWatts: snapshot.ActiveLoadWatts,
            FrequencyHz: snapshot.FrequencyHz,
            BatteryVoltageDc: snapshot.BatteryVoltageDc,
            Cell1VoltageDc: snapshot.Cell1VoltageDc,
            Cell2VoltageDc: snapshot.Cell2VoltageDc,
            BatteryPercentage: snapshot.BatteryPercentage,
            EstimatedRuntimeMinutes: snapshot.EstimatedRuntimeMinutes,
            TemperatureCelsius: snapshot.TemperatureCelsius,
            State: coreState,
            IsBeeperMuted: snapshot.IsBeeperMuted,
            IsTestInProgress: snapshot.IsTestInProgress,
            BankSpec: bankSpec,
            Timestamp: snapshot.Timestamp,
            PowerStatus: powerStatus);
    }

    public static CoreHistorySnapshot ToCoreHistory(SharedHistorySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var days = new CoreDailySummary[snapshot.RecentDays.Count];
        for (int i = 0; i < snapshot.RecentDays.Count; i++)
        {
            var d = snapshot.RecentDays[i];
            days[i] = new CoreDailySummary(
                Date: d.Date,
                EnergyKwh: d.EnergyKwh,
                PeakWatts: d.PeakWatts,
                MinInputVoltageAc: d.MinInputVoltageAc,
                MaxInputVoltageAc: d.MaxInputVoltageAc,
                AvrEventCount: d.AvrEventCount,
                OutageCount: d.OutageCount,
                BatterySeconds: d.BatterySeconds);
        }

        var outages = new CoreOutageEvent[snapshot.RecentOutages.Count];
        for (int i = 0; i < snapshot.RecentOutages.Count; i++)
        {
            var o = snapshot.RecentOutages[i];
            outages[i] = new CoreOutageEvent(
                StartedAt: o.StartedAt,
                DurationSeconds: o.DurationSeconds,
                MinBatteryVoltageDc: o.MinBatteryVoltageDc,
                PreEventAvrCount: o.PreEventAvrCount);
        }

        return new CoreHistorySnapshot(
            TodayEnergyKwh: snapshot.TodayEnergyKwh,
            SessionPeakWatts: snapshot.SessionPeakWatts,
            TodayMinInputAc: snapshot.TodayMinInputAc,
            TodayMaxInputAc: snapshot.TodayMaxInputAc,
            TodayAvrCount: snapshot.TodayAvrCount,
            TodayOutageCount: snapshot.TodayOutageCount,
            RecentDays: days,
            RecentOutages: outages);
    }
}
