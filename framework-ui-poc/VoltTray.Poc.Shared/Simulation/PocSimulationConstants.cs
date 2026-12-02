namespace VoltTray.Poc.Shared.Simulation;

public static class PocSimulationConstants
{
    public const int DefaultRandomSeed = 42;
    public const string DefaultModelName = "Forza NT-2401PRO";
    public const int DefaultRatedWatts = 1200;
    public const int DefaultRatedVa = 2400;
    public const int DefaultSeriesBatteryCount = 2;
    public const double DefaultNominalBatteryVoltageDc = 24.0;
    public const double DefaultRatedCapacityAh = 9.0;

    public const double NominalInputVoltageAc = 117.3;
    public const double NominalOutputVoltageAc = 117.3;
    public const double NominalFrequencyHz = 60.0;
    public const double NominalBatteryVoltageDc = 27.41;
    public const int NominalLoadPercentage = 14;
    public const int MinimumLoadJitterOffset = -1;
    public const int MaximumLoadJitterExclusiveOffset = 2;
    public const double DefaultSelfTestDurationSeconds = 15.0;
    public const double DefaultTickSeconds = 2.0;

    public const double PeukertExponent = 1.25;
    public const double InverterEfficiency = 0.85;
    public const double RatingDischargeHours = 20.0;
    public const int MaxCeilingMinutes = 240;
    public const int LowBatteryOverrideMinutes = 1;
    public const int MinimumEffectiveLoadPercentage = 1;
    public const int FullSoCPercentage = 100;
    public const int FallbackSoCPercentage = 90;
    public const double FullSoCBlockVoltageThreshold = 13.5;

    public const int HistoryWindowDays = 30;
    public const double WattsPerKilowatt = 1000.0;
    public const double SecondsPerHour = 3600.0;
    public const double MinutesPerHour = 60.0;
    public const double PercentageDivisor = 100.0;

    public const double InitialTodayEnergyKwh = 1.8;
    public const int InitialTodayPeakWatts = 412;
    public const double InitialTodayMinInputAc = 115.0;
    public const double InitialTodayMaxInputAc = 119.2;
    public const int InitialTodayAvrCount = 2;
    public const int InitialTodayOutageCount = 0;

    public const int Outage1DaysAgo = 6;
    public const int Outage1DurationSeconds = 240;
    public const double Outage1MinBatteryDc = 25.10;
    public const int Outage1PreEventAvrCount = 2;

    public const int Outage2DaysAgo = 11;
    public const int Outage2DurationSeconds = 840;
    public const double Outage2MinBatteryDc = 23.40;
    public const int Outage2PreEventAvrCount = 0;

    public const int Outage3DaysAgo = 19;
    public const int Outage3DurationSeconds = 120;
    public const double Outage3MinBatteryDc = 25.80;
    public const int Outage3PreEventAvrCount = 0;

    public const int DefaultDemoHour = 12;
    public static readonly DateOnly DefaultDemoDate = new(2026, 12, 15);
}
