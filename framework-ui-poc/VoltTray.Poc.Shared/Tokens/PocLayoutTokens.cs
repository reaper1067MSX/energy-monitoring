namespace VoltTray.Poc.Shared.Tokens;

public static class PocLayoutTokens
{
    public const int PopoverWidth = 400;
    public const int PopoverCardHeight = 708;
    public const int OuterMargin = 16;
    public const int ContentWidth = PopoverWidth - (OuterMargin * 2);
    public const int SectionGap = 12;
    public const int DockTopGap = 14;
    public const int ColumnGap = 12;
    public const int SubCardWidth = (ContentWidth - ColumnGap) / 2;

    public const int CardRadius = 12;
    public const int FrameRadius = CardRadius + 4;
    public const int DialogRadius = 8;
    public const int ButtonRadius = 12;
    public const int ChipRadius = 12;
    public const int BarRadius = 4;
    public const int ToggleTrackRadius = 12;

    public const int PopoverEdgeMarginPx = 8;
    public const int PopoverDebounceMs = 350;
    public const int DefaultDpi = 96;
    public const int ButtonHeight = 44;

    public const int HeaderHeight = 48;
    public const int SubCardHeight = 186;
    public const int SubCardPadding = 12;
    public const int LoadBandHeight = 98;
    public const int LoadBandPadding = 12;
    public const int BarHeight = 8;
    public const int HistoryCardHeight = 252;
    public const int HistoryCardPadding = 12;

    public const int ChipHeight = 24;
    public const int ChipHorizontalPadding = 10;
    public const int ChipIconGap = 5;
    public const int IconSizeSm = 14;
    public const int IconSizeMd = 15;
    public const int ButtonIconGap = 7;

    public const int HistoryTabHeight = 20;
    public const int HistoryTabGap = 4;
    public const int HistoryTab5DaysWidth = 46;
    public const int HistoryTabMonthWidth = 44;
    public const int HistoryTabOutagesWidth = 72;
    public const float HistoryTabContainerPadX = 3f;
    public const float HistoryTabContainerPadY = 2f;
    public const float HistoryTabContainerRadius = 7f;
    public const byte HistoryTabContainerAlpha = 55;
    public const float HistoryTabActiveRadius = 5f;
    public const byte HistoryTabActiveFillAlpha = 36;

    public const int HistoryFiveDaySlots = 5;
    public const int HistoryFiveDayWindowDays = 5;
    public const int HistoryMonthWindowDays = 30;
    public const int HistoryCalendarCols = 7;
    public const int HistoryCalendarRowsDefault = 5;
    public const int HistoryCalendarMaxRows = 6;
    public const float HistoryCalendarCellHeight = 22f;
    public const float HistoryCalendarCellGap = 5f;
    public const float HistoryCalendarCellRadius = 5f;
    public const float HistoryOutageDotRadius = 3f;
    public const float HistoryCalendarOutageDotInset = 4.5f;
    public const float HistoryCalendarLegendSquareSize = 8f;

    public const int HistoryMaxOutageRows = 3;
    public const float HistoryOutageRowHeight = 46f;
    public const float HistoryKpiFooterHeight = 44f;
    public const int HistoryKpiColumns = 4;

    public const double HistoryBarMinMaxKwh = 0.1;
    public const double HistoryBarAxisTopHeadroom = 1.18;
    public const double HistoryBarWidthRatio = 0.78;
    public const float HistoryBarCornerRadius = 6f;
    public const float HistoryBarMaxAreaHeight = 76f;
    public const float HistoryBarMinVisualHeight = 14f;
    public const float HistoryPcOffPillHeight = 6f;
    public const float HistoryPcOffPillRadius = 3f;
    public const float HistoryBarMaxPillWidth = 48f;

    public const float TooltipMaxWidth = 230f;
    public const float TooltipPadX = 9f;
    public const float TooltipPadY = 6f;
    public const float TooltipRadius = 8f;
    public const float TooltipGap = 7f;
    public const float TooltipEdgeMargin = 8f;
    public const float TooltipFontSize = 10.5f;
    public const float TooltipLineHeight = 14f;
    public const byte TooltipBorderAlpha = 36;
    public const byte TooltipShadowAlpha = 115;
    public const float TooltipShadowOffsetY = 4f;
    public const float TooltipShadowBlur = 6f;

    public const byte AcrylicDarkSurfaceAlpha = 204;
    public const byte AcrylicLightSurfaceAlpha = 218;
    public const byte AcrylicDarkInsetAlpha = 168;
    public const byte AcrylicLightInsetAlpha = 186;
    public const byte SpecularHighlightAlphaDark = 28;
    public const byte SpecularHighlightAlphaLight = 140;
    public const byte DividerAlpha = 80;
    public const byte HistoryCalendarOffFillAlpha = 18;
    public const byte HistoryCalendarOffStrokeAlpha = 95;
    public const byte HistoryCalendarActiveFillAlpha = 52;
    public const byte HistoryCalendarActiveStrokeAlpha = 135;

    public const string FontFamily = "Segoe UI Variable, Segoe UI, system-ui, sans-serif";
    public const string PrimaryFontFamily = "Segoe UI Variable";
    public const string FallbackFontFamily = "Segoe UI";
    public const float FontTitleSize = 16f;
    public const float FontSubtitleSize = 11.5f;
    public const float FontChipSize = 11.5f;
    public const float FontSectionSize = 12f;
    public const float FontMicroLabelSize = 9.5f;
    public const float FontHeroSize = 22f;
    public const float FontHeroLargeSize = 22f;
    public const float FontRuntimeSize = 13f;
    public const float FontMetricSize = 11.5f;
    public const float FontButtonSize = 12f;

    public const int LoadWarningThreshold = 60;
    public const int LoadDangerThreshold = 85;
    public const int BatteryWarningThreshold = 30;
    public const int BatteryDangerThreshold = 15;
    public const int FreeWattsCriticalThreshold = 240;
    public const int FreeWattsMediumThreshold = 540;
    public const int SessionMaxCriticalThreshold = 960;
    public const int SessionMaxMediumThreshold = 660;
    public const double HistoryKwhWarningThreshold = 3.0;
    public const double HistoryKwhDangerThreshold = 5.0;
    public const int HistoryOutagesDangerCount = 3;
    public const int HistoryOutageDangerSeconds = 600;
    public const int HistoryOutageWarningSeconds = 180;
    public const double HistoryOutageLowVoltageThreshold = 24.0;
    public const double FloatVoltagePerBatteryThreshold = 13.55;
    public const int SecondsPerMinute = 60;
    public const double WattHoursPerKwh = 1000.0;
    public const double DistinctFaultRefDeltaVolts = 0.05;
    public const double RatedRoundingStepWatts = 50.0;
    public const double PercentageScale = 100.0;

    public static readonly int[] TrayIconPx = [16, 20, 24, 32];
}
