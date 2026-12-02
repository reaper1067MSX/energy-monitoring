using VoltTray.Poc.Shared.Telemetry;

namespace VoltTray.Poc.Shared.Simulation;

public sealed class SimulatedTelemetryProvider
{
    private readonly Random _random = new(PocSimulationConstants.DefaultRandomSeed);
    private readonly Lock _lock = new();
    private readonly List<DailyTelemetrySummary> _recentDays;
    private readonly List<PowerOutageEvent> _recentOutages;

    private DateTimeOffset _currentTime;
    private DateOnly _currentDate;
    private bool _beeperMuted;
    private bool _selfTestActive;
    private TimeSpan _remainingSelfTestDuration = TimeSpan.Zero;

    private double _todayEnergyKwh;
    private int _todayPeakWatts;
    private int _sessionPeakWatts;
    private double _todayMinInputAc;
    private double _todayMaxInputAc;
    private int _todayAvrCount;
    private int _todayOutageCount;

    private UpsTelemetrySnapshot _currentTelemetry;
    private TelemetryHistorySnapshot _currentHistory;

    private static readonly (double EnergyKwh, int PeakWatts, int AvrEvents, int Outages, int BatterySeconds)[] HistoricalDayTemplates =
    [
        (1.6, 340, 1, 0, 0),    // -1d (daysAgo=1, 5-day window slot 3)
        (2.1, 420, 1, 0, 0),    // -2d (daysAgo=2, 5-day window slot 2)
        (3.4, 540, 2, 0, 0),    // -3d (daysAgo=3, 5-day window slot 1, Medium)
        (0.0, 0, 0, 0, 0),      // -4d (daysAgo=4, 5-day window slot 0, PC off)
        (2.4, 430, 1, 0, 0),    // -5d
        (3.4, 510, 2, 1, 240),  // -6d (Outage 1: 4m)
        (2.6, 445, 0, 0, 0),    // -7d
        (2.0, 390, 1, 0, 0),    // -8d
        (0.0, 0, 0, 0, 0),      // -9d (PC off)
        (1.5, 310, 0, 0, 0),    // -10d
        (3.3, 520, 0, 1, 840),  // -11d (Outage 2: 14m)
        (2.1, 405, 1, 0, 0),    // -12d
        (5.1, 720, 2, 0, 0),    // -13d (Critical kWh)
        (2.9, 480, 1, 0, 0),    // -14d
        (2.4, 415, 0, 0, 0),    // -15d
        (0.0, 0, 0, 0, 0),      // -16d (PC off)
        (1.4, 295, 0, 0, 0),    // -17d
        (3.6, 560, 2, 0, 0),    // -18d (Medium)
        (2.1, 398, 0, 1, 120),  // -19d (Outage 3: 2m)
        (2.8, 465, 1, 0, 0),    // -20d
        (2.5, 440, 1, 0, 0),    // -21d
        (2.2, 410, 0, 0, 0),    // -22d
        (0.0, 0, 0, 0, 0),      // -23d (PC off)
        (0.0, 0, 0, 0, 0),      // -24d (PC off)
        (1.9, 360, 0, 0, 0),    // -25d
        (3.1, 495, 1, 0, 0),    // -26d (Medium)
        (2.3, 412, 1, 0, 0),    // -27d
        (2.0, 375, 0, 0, 0),    // -28d
        (1.7, 350, 0, 0, 0)     // -29d
    ];

    public SimulatedTelemetryProvider(DateTimeOffset? initialTimestamp = null)
    {
        _currentTime = initialTimestamp ?? DateTimeOffset.Now;
        _currentDate = DateOnly.FromDateTime(_currentTime.LocalDateTime);

        _todayEnergyKwh = PocSimulationConstants.InitialTodayEnergyKwh;
        _todayPeakWatts = PocSimulationConstants.InitialTodayPeakWatts;
        _sessionPeakWatts = PocSimulationConstants.InitialTodayPeakWatts;
        _todayMinInputAc = PocSimulationConstants.InitialTodayMinInputAc;
        _todayMaxInputAc = PocSimulationConstants.InitialTodayMaxInputAc;
        _todayAvrCount = PocSimulationConstants.InitialTodayAvrCount;
        _todayOutageCount = PocSimulationConstants.InitialTodayOutageCount;

        _recentDays = BuildSeededRecentDays(_currentDate);
        _recentOutages = BuildSeededOutages(_currentTime);

        _currentTelemetry = BuildSample(_currentTime, advanceLoadJitter: true);
        _currentHistory = BuildHistorySnapshotUnsafe();
    }

    public static DateTimeOffset? CreateInitialTimestamp(DateOnly? demoDate)
    {
        if (demoDate is not DateOnly date)
        {
            return null;
        }

        DateTime localDateTime = date.ToDateTime(
            new TimeOnly(PocSimulationConstants.DefaultDemoHour, 0),
            DateTimeKind.Local);
        return new DateTimeOffset(localDateTime);
    }

    public static SimulatedTelemetryProvider Create(DateOnly? demoDate = null) =>
        new(CreateInitialTimestamp(demoDate));

    public UpsTelemetrySnapshot CurrentTelemetry
    {
        get
        {
            lock (_lock)
            {
                return _currentTelemetry;
            }
        }
    }

    public TelemetryHistorySnapshot CurrentHistory
    {
        get
        {
            lock (_lock)
            {
                return _currentHistory;
            }
        }
    }

    public UpsTelemetrySnapshot AdvanceTick(TimeSpan? elapsed = null)
    {
        TimeSpan step = elapsed ?? TimeSpan.FromSeconds(PocSimulationConstants.DefaultTickSeconds);
        if (step < TimeSpan.Zero)
        {
            step = TimeSpan.Zero;
        }

        lock (_lock)
        {
            _currentTime = _currentTime.Add(step);
            DateOnly sampleDate = DateOnly.FromDateTime(_currentTime.LocalDateTime);
            if (sampleDate != _currentDate)
            {
                _currentDate = sampleDate;
                _todayEnergyKwh = 0.0;
                _todayPeakWatts = 0;
                _todayMinInputAc = PocSimulationConstants.NominalInputVoltageAc;
                _todayMaxInputAc = PocSimulationConstants.NominalInputVoltageAc;
                _todayAvrCount = 0;
                _todayOutageCount = 0;
            }

            if (_selfTestActive)
            {
                _remainingSelfTestDuration -= step;
                if (_remainingSelfTestDuration <= TimeSpan.Zero)
                {
                    _selfTestActive = false;
                    _remainingSelfTestDuration = TimeSpan.Zero;
                }
            }

            _currentTelemetry = BuildSample(_currentTime, advanceLoadJitter: true);

            double dtSeconds = step.TotalSeconds;
            if (dtSeconds > 0.0)
            {
                _todayEnergyKwh +=
                    (_currentTelemetry.ActiveLoadWatts / PocSimulationConstants.WattsPerKilowatt) *
                    (dtSeconds / PocSimulationConstants.SecondsPerHour);
            }

            _sessionPeakWatts = Math.Max(_sessionPeakWatts, _currentTelemetry.ActiveLoadWatts);
            _todayPeakWatts = Math.Max(_todayPeakWatts, _currentTelemetry.ActiveLoadWatts);
            _todayMinInputAc = Math.Min(_todayMinInputAc, _currentTelemetry.InputVoltageAc);
            _todayMaxInputAc = Math.Max(_todayMaxInputAc, _currentTelemetry.InputVoltageAc);

            UpsertTodaySummaryUnsafe();
            _currentHistory = BuildHistorySnapshotUnsafe();
            return _currentTelemetry;
        }
    }

    public UpsTelemetrySnapshot ToggleBeeper()
    {
        lock (_lock)
        {
            _beeperMuted = !_beeperMuted;
            _currentTelemetry = _currentTelemetry with { IsBeeperMuted = _beeperMuted };
            return _currentTelemetry;
        }
    }

    public UpsTelemetrySnapshot TriggerSelfTest()
    {
        lock (_lock)
        {
            _selfTestActive = true;
            _remainingSelfTestDuration = TimeSpan.FromSeconds(PocSimulationConstants.DefaultSelfTestDurationSeconds);
            _currentTelemetry = _currentTelemetry with { IsTestInProgress = true };
            return _currentTelemetry;
        }
    }

    private UpsTelemetrySnapshot BuildSample(DateTimeOffset timestamp, bool advanceLoadJitter)
    {
        int loadPercentage = advanceLoadJitter
            ? PocSimulationConstants.NominalLoadPercentage +
              _random.Next(PocSimulationConstants.MinimumLoadJitterOffset, PocSimulationConstants.MaximumLoadJitterExclusiveOffset)
            : _currentTelemetry?.LoadPercentage ?? PocSimulationConstants.NominalLoadPercentage;

        int activeLoadWatts = (int)Math.Round(
            (loadPercentage / PocSimulationConstants.PercentageDivisor) * PocSimulationConstants.DefaultRatedWatts,
            MidpointRounding.AwayFromZero);

        double batteryVoltageDc = PocSimulationConstants.NominalBatteryVoltageDc;
        double cellVoltageDc = Math.Round(
            batteryVoltageDc / PocSimulationConstants.DefaultSeriesBatteryCount,
            2,
            MidpointRounding.ToEven);

        int batteryPercentage = CalculateAgmSoCPercentage(batteryVoltageDc, PocSimulationConstants.DefaultSeriesBatteryCount);
        int runtimeMinutes = EstimatePeukertRuntimeMinutes(loadPercentage);

        return new UpsTelemetrySnapshot(
            InputVoltageAc: PocSimulationConstants.NominalInputVoltageAc,
            OutputVoltageAc: PocSimulationConstants.NominalOutputVoltageAc,
            FrequencyHz: PocSimulationConstants.NominalFrequencyHz,
            FaultReferenceVoltageAc: PocSimulationConstants.NominalInputVoltageAc,
            TemperatureCelsius: null,
            LoadPercentage: loadPercentage,
            ActiveLoadWatts: activeLoadWatts,
            RatedWatts: PocSimulationConstants.DefaultRatedWatts,
            RatedVa: PocSimulationConstants.DefaultRatedVa,
            BatteryVoltageDc: batteryVoltageDc,
            Cell1VoltageDc: cellVoltageDc,
            Cell2VoltageDc: cellVoltageDc,
            BatteryPercentage: batteryPercentage,
            EstimatedRuntimeMinutes: runtimeMinutes,
            SeriesBatteryCount: PocSimulationConstants.DefaultSeriesBatteryCount,
            NominalBatteryVoltageDc: PocSimulationConstants.DefaultNominalBatteryVoltageDc,
            RatedCapacityAh: PocSimulationConstants.DefaultRatedCapacityAh,
            ModelName: PocSimulationConstants.DefaultModelName,
            State: UpsOperationalState.LineNormal,
            IsBeeperMuted: _beeperMuted,
            IsTestInProgress: _selfTestActive,
            Timestamp: timestamp);
    }

    private static int EstimatePeukertRuntimeMinutes(int loadPercentage)
    {
        double effectiveLoadPercentage = Math.Max(loadPercentage, PocSimulationConstants.MinimumEffectiveLoadPercentage);
        double activeWatts = (effectiveLoadPercentage / PocSimulationConstants.PercentageDivisor) * PocSimulationConstants.DefaultRatedWatts;
        double currentAmperes = (activeWatts / PocSimulationConstants.InverterEfficiency) / PocSimulationConstants.DefaultNominalBatteryVoltageDc;

        double runtimeHours =
            PocSimulationConstants.RatingDischargeHours *
            Math.Pow(
                PocSimulationConstants.DefaultRatedCapacityAh / (currentAmperes * PocSimulationConstants.RatingDischargeHours),
                PocSimulationConstants.PeukertExponent);

        int runtimeMinutes = (int)Math.Round(runtimeHours * PocSimulationConstants.MinutesPerHour, MidpointRounding.AwayFromZero);
        return Math.Clamp(runtimeMinutes, PocSimulationConstants.LowBatteryOverrideMinutes, PocSimulationConstants.MaxCeilingMinutes);
    }

    private static int CalculateAgmSoCPercentage(double batteryVoltageDc, int seriesCount)
    {
        double blockVoltage = batteryVoltageDc / Math.Max(1, seriesCount);
        return blockVoltage >= PocSimulationConstants.FullSoCBlockVoltageThreshold
            ? PocSimulationConstants.FullSoCPercentage
            : PocSimulationConstants.FallbackSoCPercentage;
    }

    private List<DailyTelemetrySummary> BuildSeededRecentDays(DateOnly today)
    {
        var list = new List<DailyTelemetrySummary>(PocSimulationConstants.HistoryWindowDays);

        for (int daysAgo = PocSimulationConstants.HistoryWindowDays - 1; daysAgo >= 1; daysAgo--)
        {
            (double energyKwh, int peakWatts, int avrEvents, int outages, int batterySeconds) = HistoricalDayTemplates[daysAgo - 1];
            DateOnly date = today.AddDays(-daysAgo);
            double? minAc = energyKwh > 0.0 ? PocSimulationConstants.InitialTodayMinInputAc : null;
            double? maxAc = energyKwh > 0.0 ? PocSimulationConstants.InitialTodayMaxInputAc : null;

            list.Add(new DailyTelemetrySummary(
                Date: date,
                EnergyKwh: energyKwh,
                PeakWatts: peakWatts,
                MinInputVoltageAc: minAc,
                MaxInputVoltageAc: maxAc,
                AvrEventCount: avrEvents,
                OutageCount: outages,
                BatterySeconds: batterySeconds));
        }

        list.Add(BuildTodaySummaryUnsafe());
        return list;
    }

    private static List<PowerOutageEvent> BuildSeededOutages(DateTimeOffset now) =>
    [
        new PowerOutageEvent(
            StartedAt: now.AddDays(-PocSimulationConstants.Outage1DaysAgo),
            DurationSeconds: PocSimulationConstants.Outage1DurationSeconds,
            MinBatteryVoltageDc: PocSimulationConstants.Outage1MinBatteryDc,
            PreEventAvrCount: PocSimulationConstants.Outage1PreEventAvrCount),
        new PowerOutageEvent(
            StartedAt: now.AddDays(-PocSimulationConstants.Outage2DaysAgo),
            DurationSeconds: PocSimulationConstants.Outage2DurationSeconds,
            MinBatteryVoltageDc: PocSimulationConstants.Outage2MinBatteryDc,
            PreEventAvrCount: PocSimulationConstants.Outage2PreEventAvrCount),
        new PowerOutageEvent(
            StartedAt: now.AddDays(-PocSimulationConstants.Outage3DaysAgo),
            DurationSeconds: PocSimulationConstants.Outage3DurationSeconds,
            MinBatteryVoltageDc: PocSimulationConstants.Outage3MinBatteryDc,
            PreEventAvrCount: PocSimulationConstants.Outage3PreEventAvrCount)
    ];

    private DailyTelemetrySummary BuildTodaySummaryUnsafe() => new(
        Date: _currentDate,
        EnergyKwh: Math.Round(_todayEnergyKwh, 4),
        PeakWatts: _todayPeakWatts,
        MinInputVoltageAc: _todayMinInputAc,
        MaxInputVoltageAc: _todayMaxInputAc,
        AvrEventCount: _todayAvrCount,
        OutageCount: _todayOutageCount,
        BatterySeconds: 0);

    private void UpsertTodaySummaryUnsafe()
    {
        DailyTelemetrySummary summary = BuildTodaySummaryUnsafe();
        int existingIndex = _recentDays.FindIndex(d => d.Date == _currentDate);
        if (existingIndex >= 0)
        {
            _recentDays[existingIndex] = summary;
            return;
        }

        _recentDays.Add(summary);
        if (_recentDays.Count > PocSimulationConstants.HistoryWindowDays)
        {
            _recentDays.RemoveAt(0);
        }
    }

    private TelemetryHistorySnapshot BuildHistorySnapshotUnsafe() => new(
        TodayEnergyKwh: _todayEnergyKwh,
        SessionPeakWatts: _sessionPeakWatts,
        TodayMinInputAc: _todayMinInputAc,
        TodayMaxInputAc: _todayMaxInputAc,
        TodayAvrCount: _todayAvrCount,
        TodayOutageCount: _todayOutageCount,
        RecentDays: [.. _recentDays],
        RecentOutages: [.. _recentOutages]);
}
