using System;
using System.Collections.Generic;
using System.Globalization;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Robots
{
    #region Enums & Strategy Data Contracts

    public enum BiasDirection
    {
        Neutral = 0,
        Bullish = 1,
        Bearish = 2
    }

    public enum ZoneTier
    {
        M15Primary = 1,
        M5Continuation = 2,
        H1Extreme = 3,
        M15Breaker = 4
    }

    public enum M5TriggerKind
    {
        None = 0,
        Engulfing = 1,
        RejectionPin = 2,
        MicroChoch = 3,
        FvgRetest = 4,
        BaseBreakout = 5
    }

    public struct BarSnapshot
    {
        public DateTime OpenTimeUtc { get; set; }
        public double Open { get; set; }
        public double High { get; set; }
        public double Low { get; set; }
        public double Close { get; set; }
        public double TickVolume { get; set; }

        public double Range => High - Low;
        public double Body => Math.Abs(Close - Open);
        public double UpperWick => High - Math.Max(Open, Close);
        public double LowerWick => Math.Min(Open, Close) - Low;
        public bool IsBullish => Close > Open;
        public bool IsBearish => Close < Open;

        public double ClosePositionInRange
        {
            get
            {
                double r = High - Low;
                return r > 0.0 ? (Close - Low) / r : 0.5;
            }
        }
    }

    public sealed class SndZone
    {
        public string Id { get; set; }
        public ZoneTier Tier { get; set; }
        public bool IsDemand { get; set; }
        public double Proximal { get; set; }
        public double Distal { get; set; }
        public DateTime FormedAtUtc { get; set; }
        public DateTime ConfirmedAtUtc { get; set; }
        public int ConfirmedBarIndex { get; set; }
        public int TouchCount { get; set; }
        public bool IsMitigated { get; set; }
        public bool HasFvg { get; set; }
        public bool HasBos { get; set; }
        public double QualityScore { get; set; }

        public double Low => Math.Min(Proximal, Distal);
        public double High => Math.Max(Proximal, Distal);
        public double Height => Math.Abs(Proximal - Distal);
    }

    public sealed class H1BiasResult
    {
        public BiasDirection Direction { get; set; }
        public double EmaValue { get; set; }
        public double LastSwingHigh { get; set; }
        public double LastSwingLow { get; set; }
        public List<SndZone> ExtremeZones { get; set; } = new List<SndZone>();
        public string Reason { get; set; }
    }

    public sealed class M5TriggerSignal
    {
        public M5TriggerKind TriggerKind { get; set; }
        public ZoneTier ZoneTier { get; set; }
        public string ZoneId { get; set; }
        public TradeType Direction { get; set; }
        public double EntryPrice { get; set; }
        public double RawStopLossPrice { get; set; }
        public double TakeProfitPrice { get; set; }
        public double ZoneProximal { get; set; }
        public double ZoneDistal { get; set; }
        public string Reason { get; set; }
    }

    public sealed class OrderSizingResult
    {
        public bool IsValid { get; set; }
        public double VolumeInUnits { get; set; }
        public double StopLossPrice { get; set; }
        public double TakeProfitPrice { get; set; }
        public double SlDistancePrice { get; set; }
        public double SlPips { get; set; }
        public double TpPips { get; set; }
        public string Comment { get; set; }
        public string RejectionReason { get; set; }
    }

    public sealed class DailyProtectionState
    {
        public bool IsLossHalted { get; set; }
        public bool IsTargetLocked { get; set; }
        public bool IsHardCapHit { get; set; }
        public bool IsGreenDayArmed { get; set; }
        public bool IsGreenDayFloorHit { get; set; }
        public double RealizedPnlPercent { get; set; }
        public double TotalPnlPercent { get; set; }
    }

    public sealed class TrackedPositionState
    {
        public int PositionId { get; set; }
        public ZoneTier ZoneTier { get; set; }
        public M5TriggerKind TriggerKind { get; set; }
        public string ZoneId { get; set; }
        public double InitialRiskPrice { get; set; }
        public double TargetPrice { get; set; }
        public bool PartialTaken { get; set; }
        public bool PartialUnsplittable { get; set; }
        public bool BreakevenMoved { get; set; }
        public double MaxFavorableR { get; set; }
        public double KnownVolume { get; set; }
        public DateTime LastModifyAttemptUtc { get; set; }
        public DateTime LastCloseAttemptUtc { get; set; }
    }

    public sealed class SndStrategyParams
    {
        // 1. Session & Vietnam Schedule
        public int SessionStartHourVn { get; set; } = 9;
        public int SessionEndHourVn { get; set; } = 19;
        public int EntryCutoffMinutesBeforeEnd { get; set; } = 15;
        public bool HardCloseAtSessionEnd { get; set; } = true;
        public int BlackoutStartHourVn { get; set; } = 0;
        public int BlackoutEndHourVn { get; set; } = 0;

        // 2. HTF Bias & Zone Detection
        public bool EnableH1BiasFilter { get; set; } = true;
        public int H1FastEmaPeriod { get; set; } = 20;
        public int H1EmaPeriod { get; set; } = 50;
        public bool RequireH1DualEmaAlignment { get; set; } = false;
        public int H1SwingLookback { get; set; } = 12;
        public bool AllowH1ExtremeCounterTrend { get; set; } = true;
        public bool EnableTier1M15Zones { get; set; } = true;
        public bool EnableTier2M5Zones { get; set; } = true;
        public int AtrPeriod { get; set; } = 14;
        public int MaxBaseCandles { get; set; } = 4;
        public double MaxBaseBodyAtr { get; set; } = 0.80;
        public double MinZoneWidthAtr { get; set; } = 0.25;
        public double MaxZoneWidthAtr { get; set; } = 1.80;
        public double MinDepartureBodyAtr { get; set; } = 1.20;
        public double MinDepartureBodyRatio { get; set; } = 0.60;
        public bool AllowTwoBarDisplacement { get; set; } = true;
        public bool RequireFvg { get; set; } = true;
        public bool RequireBos { get; set; } = true;
        public bool RequireBothFvgAndBos { get; set; } = false;
        public int BosLookbackBars { get; set; } = 10;
        public int MaxZoneTouches { get; set; } = 1;
        public int MaxZoneAgeBarsM15 { get; set; } = 200;
        public int MaxZoneAgeBarsM5 { get; set; } = 144;

        // 3. M5 Entry Trigger & Filters
        public bool EnableEngulfingTrigger { get; set; } = true;
        public bool EnableRejectionTrigger { get; set; } = true;
        public bool EnableMicroChochTrigger { get; set; } = true;
        public bool EnableFvgRetestTrigger { get; set; } = true;
        public double MinTriggerBodyRatio { get; set; } = 0.45;
        public double MinRejectionWickRatio { get; set; } = 0.35;
        public double MaxClosePositionInRange { get; set; } = 0.35;
        public int MicroChochLookbackBars { get; set; } = 5;
        public double ZoneTouchToleranceAtr { get; set; } = 0.15;
        public double MaxEntryDistanceZoneMult { get; set; } = 1.25;
        public double MaxSpreadAtr { get; set; } = 0.25;
        public double MaxAbsoluteSpreadPrice { get; set; } = 1.00;

        // 4. Trade Management & Targets
        public double SlBufferAtr { get; set; } = 0.25;
        public double MinSlPrice { get; set; } = 1.50;
        public double MaxSlAtr { get; set; } = 3.00;
        public double TargetRR { get; set; } = 2.50;
        public double PartialCloseRR { get; set; } = 1.00;
        public double PartialClosePercent { get; set; } = 50.0;
        public double BreakevenTriggerRR { get; set; } = 1.00;
        public int BreakevenBufferTicks { get; set; } = 15;
        public double TrailingTriggerRR { get; set; } = 1.50;
        public int TrailingLookbackBars { get; set; } = 5;

        // 5. FTMO Daily Risk & Profit Caps
        public double RiskPercent { get; set; } = 0.25;
        public int MaxTradesPerDay { get; set; } = 5;
        public int MaxConcurrentPositions { get; set; } = 1;
        public int MaxConsecutiveLosses { get; set; } = 2;
        public int MinBarsBetweenTrades { get; set; } = 3;
        public double DailyProfitTargetPercent { get; set; } = 0.75;
        public double DailyHardProfitCapPercent { get; set; } = 1.00;
        public bool EnableGreenDayProtection { get; set; } = true;
        public double GreenDayTriggerPercent { get; set; } = 0.40;
        public double GreenDayFloorPercent { get; set; } = 0.15;
        public double MaxDailyLossPercent { get; set; } = 1.00;
        public string BotLabel { get; set; } = "SND_XAU_FTMO";

        // 6. On-Chart Visuals & HUD
        public bool EnableChartVisuals { get; set; } = true;
        public int MaxDisplayedZones { get; set; } = 8;
        public bool ShowHudAtTopRight { get; set; } = true;

        // 7. v2.0 Step-1 Fast-Pass Pillars
        public bool EnableBreakerFlipZones { get; set; } = false;
        public bool EnableBaseBreakoutSetup { get; set; } = false;
        public int CompressionBars { get; set; } = 3;
        public double CompressionMaxBarAtr { get; set; } = 0.75;
        public double CompressionMinBreakoutAtr { get; set; } = 0.90;
        public bool EnableBreakevenPyramidAddon { get; set; } = false;
        public bool EnableProfitCushionScaling { get; set; } = false;
        public double StartingAccountBalance { get; set; } = 100000.0;
        public double ProfitCushionThresholdPercent { get; set; } = 1.50;
        public double CushionRiskPercent { get; set; } = 0.50;
        public bool EnableSmartSessionEndRunner { get; set; } = false;
        public double SmartRunnerMinProfitR { get; set; } = 1.00;
        public double SmartRunnerLockR { get; set; } = 0.50;
        public int RunnerHardCloseHourVn { get; set; } = 22;

        public SndStrategyParams Clone()
        {
            return (SndStrategyParams)MemberwiseClone();
        }
    }

    #endregion

    /// <summary>
    /// XAUUSD Supply &amp; Demand Day-Scalping cBot engineered for the FTMO 2-Step Challenge.
    /// Trades 09:00-19:00 Vietnam Time (UTC+7), risks 0.25% per trade, enforces Daily Profit Caps
    /// and Green-Day Protection, and renders Supply/Demand zones + live FTMO HUD on chart.
    /// Single-file cTrader Cloud compatible (AccessRights.None, zero external dependencies).
    /// </summary>
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None, DefaultSymbolName = "XAUUSD", DefaultTimeFrame = "M5")]
    public class SuppliesnDemandsScalping : Robot
    {
        private static readonly TimeSpan ActionRetryCooldown = TimeSpan.FromSeconds(5);

        #region Parameters — 1. Session & Vietnam Schedule

        [Parameter("Session Start Hour (VN UTC+7)", DefaultValue = 9, MinValue = 0, MaxValue = 23, Step = 1, Group = "1. Session & Vietnam Schedule")]
        public int SessionStartHourVn { get; set; }

        [Parameter("Session End Hour (VN UTC+7)", DefaultValue = 19, MinValue = 1, MaxValue = 24, Step = 1, Group = "1. Session & Vietnam Schedule")]
        public int SessionEndHourVn { get; set; }

        [Parameter("Entry Cutoff Mins Before End", DefaultValue = 15, MinValue = 0, MaxValue = 120, Step = 5, Group = "1. Session & Vietnam Schedule")]
        public int EntryCutoffMinutesBeforeEnd { get; set; }

        [Parameter("Hard Close At Session End", DefaultValue = true, Group = "1. Session & Vietnam Schedule")]
        public bool HardCloseAtSessionEnd { get; set; }

        [Parameter("Blackout Start Hour VN (0=Off)", DefaultValue = 0, MinValue = 0, MaxValue = 23, Step = 1, Group = "1. Session & Vietnam Schedule")]
        public int BlackoutStartHourVn { get; set; }

        [Parameter("Blackout End Hour VN (0=Off)", DefaultValue = 0, MinValue = 0, MaxValue = 24, Step = 1, Group = "1. Session & Vietnam Schedule")]
        public int BlackoutEndHourVn { get; set; }

        #endregion

        #region Parameters — 2. HTF Bias & Zone Detection

        [Parameter("Enable H1 Bias Filter", DefaultValue = true, Group = "2. HTF Bias & Zone Detection")]
        public bool EnableH1BiasFilter { get; set; }

        [Parameter("H1 Fast EMA Period", DefaultValue = 20, MinValue = 5, MaxValue = 100, Step = 5, Group = "2. HTF Bias & Zone Detection")]
        public int H1FastEmaPeriod { get; set; }

        [Parameter("H1 EMA Period", DefaultValue = 50, MinValue = 10, MaxValue = 200, Step = 5, Group = "2. HTF Bias & Zone Detection")]
        public int H1EmaPeriod { get; set; }

        [Parameter("Require H1 Dual EMA Align", DefaultValue = false, Group = "2. HTF Bias & Zone Detection")]
        public bool RequireH1DualEmaAlignment { get; set; }

        [Parameter("H1 Swing Lookback", DefaultValue = 12, MinValue = 4, MaxValue = 48, Step = 1, Group = "2. HTF Bias & Zone Detection")]
        public int H1SwingLookback { get; set; }

        [Parameter("Allow H1 Extreme Counter-Trend", DefaultValue = true, Group = "2. HTF Bias & Zone Detection")]
        public bool AllowH1ExtremeCounterTrend { get; set; }

        [Parameter("Enable Tier 1 (M15 Zones)", DefaultValue = true, Group = "2. HTF Bias & Zone Detection")]
        public bool EnableTier1M15Zones { get; set; }

        [Parameter("Enable Tier 2 (M5 Zones)", DefaultValue = true, Group = "2. HTF Bias & Zone Detection")]
        public bool EnableTier2M5Zones { get; set; }

        [Parameter("ATR Period", DefaultValue = 14, MinValue = 5, MaxValue = 50, Step = 1, Group = "2. HTF Bias & Zone Detection")]
        public int AtrPeriod { get; set; }

        [Parameter("Max Base Candles", DefaultValue = 4, MinValue = 1, MaxValue = 6, Step = 1, Group = "2. HTF Bias & Zone Detection")]
        public int MaxBaseCandles { get; set; }

        [Parameter("Max Base Body (ATR)", DefaultValue = 0.80, MinValue = 0.20, MaxValue = 2.00, Step = 0.05, Group = "2. HTF Bias & Zone Detection")]
        public double MaxBaseBodyAtr { get; set; }

        [Parameter("Min Zone Width (ATR)", DefaultValue = 0.25, MinValue = 0.05, MaxValue = 1.50, Step = 0.05, Group = "2. HTF Bias & Zone Detection")]
        public double MinZoneWidthAtr { get; set; }

        [Parameter("Max Zone Width (ATR)", DefaultValue = 1.80, MinValue = 0.50, MaxValue = 4.00, Step = 0.10, Group = "2. HTF Bias & Zone Detection")]
        public double MaxZoneWidthAtr { get; set; }

        [Parameter("Min Departure Body (ATR)", DefaultValue = 1.20, MinValue = 0.50, MaxValue = 3.50, Step = 0.10, Group = "2. HTF Bias & Zone Detection")]
        public double MinDepartureBodyAtr { get; set; }

        [Parameter("Min Departure Body Ratio", DefaultValue = 0.60, MinValue = 0.30, MaxValue = 0.90, Step = 0.05, Group = "2. HTF Bias & Zone Detection")]
        public double MinDepartureBodyRatio { get; set; }

        [Parameter("Allow 2-Bar Displacement", DefaultValue = true, Group = "2. HTF Bias & Zone Detection")]
        public bool AllowTwoBarDisplacement { get; set; }

        [Parameter("Require FVG Imbalance", DefaultValue = true, Group = "2. HTF Bias & Zone Detection")]
        public bool RequireFvg { get; set; }

        [Parameter("Require Break of Structure", DefaultValue = true, Group = "2. HTF Bias & Zone Detection")]
        public bool RequireBos { get; set; }

        [Parameter("Require Both FVG & BOS", DefaultValue = false, Group = "2. HTF Bias & Zone Detection")]
        public bool RequireBothFvgAndBos { get; set; }

        [Parameter("BOS Lookback Bars", DefaultValue = 10, MinValue = 3, MaxValue = 40, Step = 1, Group = "2. HTF Bias & Zone Detection")]
        public int BosLookbackBars { get; set; }

        [Parameter("Max Zone Touches", DefaultValue = 1, MinValue = 1, MaxValue = 3, Step = 1, Group = "2. HTF Bias & Zone Detection")]
        public int MaxZoneTouches { get; set; }

        [Parameter("Max M15 Zone Age (Bars)", DefaultValue = 200, MinValue = 24, MaxValue = 500, Step = 10, Group = "2. HTF Bias & Zone Detection")]
        public int MaxZoneAgeBarsM15 { get; set; }

        [Parameter("Max M5 Zone Age (Bars)", DefaultValue = 144, MinValue = 24, MaxValue = 500, Step = 12, Group = "2. HTF Bias & Zone Detection")]
        public int MaxZoneAgeBarsM5 { get; set; }

        #endregion

        #region Parameters — 3. M5 Entry Trigger & Filters

        [Parameter("Enable Engulfing Trigger", DefaultValue = true, Group = "3. M5 Entry Trigger & Filters")]
        public bool EnableEngulfingTrigger { get; set; }

        [Parameter("Enable Rejection Pin Trigger", DefaultValue = true, Group = "3. M5 Entry Trigger & Filters")]
        public bool EnableRejectionTrigger { get; set; }

        [Parameter("Enable Micro-CHOCH Trigger", DefaultValue = true, Group = "3. M5 Entry Trigger & Filters")]
        public bool EnableMicroChochTrigger { get; set; }

        [Parameter("Enable FVG Retest Trigger", DefaultValue = true, Group = "3. M5 Entry Trigger & Filters")]
        public bool EnableFvgRetestTrigger { get; set; }

        [Parameter("Min Trigger Body Ratio", DefaultValue = 0.45, MinValue = 0.15, MaxValue = 0.90, Step = 0.05, Group = "3. M5 Entry Trigger & Filters")]
        public double MinTriggerBodyRatio { get; set; }

        [Parameter("Min Rejection Wick Ratio", DefaultValue = 0.35, MinValue = 0.15, MaxValue = 0.85, Step = 0.05, Group = "3. M5 Entry Trigger & Filters")]
        public double MinRejectionWickRatio { get; set; }

        [Parameter("Max Close Pos In Range", DefaultValue = 0.35, MinValue = 0.10, MaxValue = 0.50, Step = 0.05, Group = "3. M5 Entry Trigger & Filters")]
        public double MaxClosePositionInRange { get; set; }

        [Parameter("Micro-CHOCH Lookback Bars", DefaultValue = 5, MinValue = 2, MaxValue = 15, Step = 1, Group = "3. M5 Entry Trigger & Filters")]
        public int MicroChochLookbackBars { get; set; }

        [Parameter("Zone Touch Tolerance (ATR)", DefaultValue = 0.15, MinValue = 0.0, MaxValue = 1.0, Step = 0.05, Group = "3. M5 Entry Trigger & Filters")]
        public double ZoneTouchToleranceAtr { get; set; }

        [Parameter("Max Entry Dist (Zone Mult)", DefaultValue = 1.25, MinValue = 0.5, MaxValue = 3.0, Step = 0.1, Group = "3. M5 Entry Trigger & Filters")]
        public double MaxEntryDistanceZoneMult { get; set; }

        [Parameter("Max Spread (ATR)", DefaultValue = 0.25, MinValue = 0.05, MaxValue = 2.0, Step = 0.05, Group = "3. M5 Entry Trigger & Filters")]
        public double MaxSpreadAtr { get; set; }

        [Parameter("Max Absolute Spread ($)", DefaultValue = 1.00, MinValue = 0.0, MaxValue = 10.0, Step = 0.05, Group = "3. M5 Entry Trigger & Filters")]
        public double MaxAbsoluteSpreadPrice { get; set; }

        #endregion

        #region Parameters — 4. Trade Management & Targets

        [Parameter("SL Buffer (M5 ATR)", DefaultValue = 0.25, MinValue = 0.0, MaxValue = 1.5, Step = 0.05, Group = "4. Trade Management & Targets")]
        public double SlBufferAtr { get; set; }

        [Parameter("Min SL Price ($)", DefaultValue = 1.50, MinValue = 0.20, MaxValue = 20.0, Step = 0.10, Group = "4. Trade Management & Targets")]
        public double MinSlPrice { get; set; }

        [Parameter("Max SL (M5 ATR)", DefaultValue = 3.00, MinValue = 0.80, MaxValue = 10.0, Step = 0.20, Group = "4. Trade Management & Targets")]
        public double MaxSlAtr { get; set; }

        [Parameter("Target RR", DefaultValue = 2.50, MinValue = 1.0, MaxValue = 8.0, Step = 0.1, Group = "4. Trade Management & Targets")]
        public double TargetRR { get; set; }

        [Parameter("Partial Close RR", DefaultValue = 1.00, MinValue = 0.5, MaxValue = 5.0, Step = 0.1, Group = "4. Trade Management & Targets")]
        public double PartialCloseRR { get; set; }

        [Parameter("Partial Close % (0=Off)", DefaultValue = 50.0, MinValue = 0.0, MaxValue = 90.0, Step = 5.0, Group = "4. Trade Management & Targets")]
        public double PartialClosePercent { get; set; }

        [Parameter("Breakeven Trigger RR (0=Off)", DefaultValue = 1.00, MinValue = 0.0, MaxValue = 5.0, Step = 0.1, Group = "4. Trade Management & Targets")]
        public double BreakevenTriggerRR { get; set; }

        [Parameter("Breakeven Buffer Ticks", DefaultValue = 15, MinValue = 0, MaxValue = 100, Step = 5, Group = "4. Trade Management & Targets")]
        public int BreakevenBufferTicks { get; set; }

        [Parameter("Trailing Trigger RR (0=Off)", DefaultValue = 1.50, MinValue = 0.0, MaxValue = 6.0, Step = 0.1, Group = "4. Trade Management & Targets")]
        public double TrailingTriggerRR { get; set; }

        [Parameter("Trailing Lookback Bars", DefaultValue = 5, MinValue = 1, MaxValue = 20, Step = 1, Group = "4. Trade Management & Targets")]
        public int TrailingLookbackBars { get; set; }

        #endregion

        #region Parameters — 5. FTMO Daily Risk & Profit Caps

        [Parameter("Risk % Per Trade", DefaultValue = 0.25, MinValue = 0.05, MaxValue = 2.0, Step = 0.05, Group = "5. FTMO Daily Risk & Profit Caps")]
        public double RiskPercent { get; set; }

        [Parameter("Max Trades Per Day", DefaultValue = 5, MinValue = 1, MaxValue = 20, Step = 1, Group = "5. FTMO Daily Risk & Profit Caps")]
        public int MaxTradesPerDay { get; set; }

        [Parameter("Max Concurrent Positions", DefaultValue = 1, MinValue = 1, MaxValue = 5, Step = 1, Group = "5. FTMO Daily Risk & Profit Caps")]
        public int MaxConcurrentPositions { get; set; }

        [Parameter("Max Consecutive Losses", DefaultValue = 2, MinValue = 1, MaxValue = 10, Step = 1, Group = "5. FTMO Daily Risk & Profit Caps")]
        public int MaxConsecutiveLosses { get; set; }

        [Parameter("Min Bars Between Trades", DefaultValue = 3, MinValue = 0, MaxValue = 50, Step = 1, Group = "5. FTMO Daily Risk & Profit Caps")]
        public int MinBarsBetweenTrades { get; set; }

        [Parameter("Daily Profit Target % (Soft)", DefaultValue = 0.75, MinValue = 0.0, MaxValue = 10.0, Step = 0.05, Group = "5. FTMO Daily Risk & Profit Caps")]
        public double DailyProfitTargetPercent { get; set; }

        [Parameter("Daily Hard Profit Cap % (0=Off)", DefaultValue = 1.00, MinValue = 0.0, MaxValue = 10.0, Step = 0.05, Group = "5. FTMO Daily Risk & Profit Caps")]
        public double DailyHardProfitCapPercent { get; set; }

        [Parameter("Enable Green-Day Protection", DefaultValue = true, Group = "5. FTMO Daily Risk & Profit Caps")]
        public bool EnableGreenDayProtection { get; set; }

        [Parameter("Green-Day Trigger %", DefaultValue = 0.40, MinValue = 0.10, MaxValue = 5.0, Step = 0.05, Group = "5. FTMO Daily Risk & Profit Caps")]
        public double GreenDayTriggerPercent { get; set; }

        [Parameter("Green-Day Floor %", DefaultValue = 0.15, MinValue = 0.0, MaxValue = 5.0, Step = 0.05, Group = "5. FTMO Daily Risk & Profit Caps")]
        public double GreenDayFloorPercent { get; set; }

        [Parameter("Max Daily Loss % (PDLL)", DefaultValue = 1.00, MinValue = 0.25, MaxValue = 5.0, Step = 0.25, Group = "5. FTMO Daily Risk & Profit Caps")]
        public double MaxDailyLossPercent { get; set; }

        [Parameter("Bot Label", DefaultValue = "SND_XAU_FTMO", Group = "5. FTMO Daily Risk & Profit Caps")]
        public string BotLabel { get; set; }

        #endregion

        #region Parameters — 6. On-Chart Visuals & HUD

        [Parameter("Enable Chart Visuals & HUD", DefaultValue = true, Group = "6. On-Chart Visuals & HUD")]
        public bool EnableChartVisuals { get; set; }

        [Parameter("Max Displayed Zones", DefaultValue = 8, MinValue = 2, MaxValue = 20, Step = 1, Group = "6. On-Chart Visuals & HUD")]
        public int MaxDisplayedZones { get; set; }

        [Parameter("Show HUD At Top-Right", DefaultValue = true, Group = "6. On-Chart Visuals & HUD")]
        public bool ShowHudAtTopRight { get; set; }

        #endregion

        #region Parameters — 7. v2.0 Step-1 Fast-Pass Pillars

        [Parameter("Enable Breaker/Flip Zones", DefaultValue = false, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public bool EnableBreakerFlipZones { get; set; }

        [Parameter("Enable Base Compression Breakout", DefaultValue = false, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public bool EnableBaseBreakoutSetup { get; set; }

        [Parameter("Compression Bars", DefaultValue = 3, MinValue = 2, MaxValue = 6, Step = 1, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public int CompressionBars { get; set; }

        [Parameter("Compression Max Bar (ATR)", DefaultValue = 0.75, MinValue = 0.30, MaxValue = 1.50, Step = 0.05, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public double CompressionMaxBarAtr { get; set; }

        [Parameter("Compression Min Breakout (ATR)", DefaultValue = 0.90, MinValue = 0.50, MaxValue = 2.00, Step = 0.05, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public double CompressionMinBreakoutAtr { get; set; }

        [Parameter("Enable BE Pyramid Add-On", DefaultValue = false, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public bool EnableBreakevenPyramidAddon { get; set; }

        [Parameter("Enable Profit Cushion Scaling", DefaultValue = false, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public bool EnableProfitCushionScaling { get; set; }

        [Parameter("Starting Account Balance ($)", DefaultValue = 100000.0, MinValue = 1000.0, MaxValue = 10000000.0, Step = 1000.0, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public double StartingAccountBalance { get; set; }

        [Parameter("Profit Cushion Threshold %", DefaultValue = 1.50, MinValue = 0.25, MaxValue = 10.0, Step = 0.25, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public double ProfitCushionThresholdPercent { get; set; }

        [Parameter("Cushion Risk %", DefaultValue = 0.50, MinValue = 0.10, MaxValue = 2.0, Step = 0.05, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public double CushionRiskPercent { get; set; }

        [Parameter("Enable Smart 19:00 VN Runner", DefaultValue = false, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public bool EnableSmartSessionEndRunner { get; set; }

        [Parameter("Smart Runner Min Profit (R)", DefaultValue = 1.00, MinValue = 0.25, MaxValue = 3.0, Step = 0.25, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public double SmartRunnerMinProfitR { get; set; }

        [Parameter("Smart Runner Lock SL (R)", DefaultValue = 0.50, MinValue = 0.0, MaxValue = 2.0, Step = 0.10, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public double SmartRunnerLockR { get; set; }

        [Parameter("Runner Hard Close Hour (VN)", DefaultValue = 22, MinValue = 19, MaxValue = 24, Step = 1, Group = "7. v2.0 Step-1 Fast-Pass Pillars")]
        public int RunnerHardCloseHourVn { get; set; }

        #endregion

        #region Runtime State

        private Bars _m15Bars;
        private Bars _h1Bars;
        private AverageTrueRange _m5Atr;
        private AverageTrueRange _m15Atr;
        private AverageTrueRange _h1Atr;
        private TimeSpan _primaryDuration;
        private readonly TimeSpan _m15Duration = TimeSpan.FromMinutes(15);
        private readonly TimeSpan _h1Duration = TimeSpan.FromHours(1);
        private DateTime _lastProcessedClosedBarOpenUtc = DateTime.MinValue;

        private DateTime _currentTradingDateVn;
        private DateTime _tradingDayStartUtc;
        private double _dayStartEquity;
        private double _dailyRealizedProfit;
        private int _tradesToday;
        private int _consecutiveLosses;
        private int _barsSinceLastTrade = 9999;
        private DailyProtectionState _protection = new DailyProtectionState();
        private string _effectiveLabel;

        private readonly Dictionary<int, TrackedPositionState> _trackedPositions = new Dictionary<int, TrackedPositionState>();
        private readonly HashSet<int> _countedPositionIdsToday = new HashSet<int>();
        private readonly HashSet<string> _tradedZoneIds = new HashSet<string>(StringComparer.Ordinal);

        // Visuals & HUD
        private string _visualPrefix;
        private readonly HashSet<string> _drawnChartObjects = new HashSet<string>(StringComparer.Ordinal);
        private Border _hudBorder;
        private TextBlock _hudText;
        private H1BiasResult _lastH1Bias = new H1BiasResult { Direction = BiasDirection.Neutral, Reason = "Warming up" };
        private List<SndZone> _lastActiveZones = new List<SndZone>();
        private DateTime _lastHudRefreshUtc = DateTime.MinValue;

        #endregion

        protected override void OnStart()
        {
            _effectiveLabel = string.IsNullOrWhiteSpace(BotLabel) ? "SND_XAU_FTMO" : BotLabel.Trim();
            _visualPrefix = "SNDHUD_" + _effectiveLabel + "_" + SymbolName;

            if (TimeFrame != TimeFrame.Minute5)
                Print("[INIT_WARN] Chart timeframe is {0}; this cBot is calibrated for M5 trigger execution.", TimeFrame);

            _m15Bars = TimeFrame == TimeFrame.Minute15 ? Bars : MarketData.GetBars(TimeFrame.Minute15, SymbolName);
            _h1Bars = TimeFrame == TimeFrame.Hour ? Bars : MarketData.GetBars(TimeFrame.Hour, SymbolName);

            _m5Atr = Indicators.AverageTrueRange(Bars, AtrPeriod, MovingAverageType.WilderSmoothing);
            _m15Atr = Indicators.AverageTrueRange(_m15Bars, AtrPeriod, MovingAverageType.WilderSmoothing);
            _h1Atr = Indicators.AverageTrueRange(_h1Bars, AtrPeriod, MovingAverageType.WilderSmoothing);
            SndScalpingStrategyCore.TryResolveTimeFrameDuration(TimeFrame, out _primaryDuration);

            var utcNow = EnsureUtc(Server.Time);
            var dayBounds = SndScalpingStrategyCore.GetVietnamTradingDayBoundsUtc(utcNow);
            _currentTradingDateVn = dayBounds.TradingDateVn;
            _tradingDayStartUtc = dayBounds.DayStartUtc;

            RecoverStateOnStart(utcNow);

            Positions.Modified += OnPositionModified;
            Positions.Closed += OnPositionClosed;

            if (EnableChartVisuals)
                InitializeHud();

            EvaluateDailyProtection(utcNow);
            RefreshChartVisuals(utcNow, force: true);
        }

        protected override void OnStop()
        {
            Positions.Modified -= OnPositionModified;
            Positions.Closed -= OnPositionClosed;

            ClearAllChartVisuals();

            Print("[STOP] Label={0} | VnDate={1:yyyy-MM-dd} | Trades={2}/{3} | ConsecLoss={4}/{5} | Realized={6:F2} | Halted={7}",
                _effectiveLabel,
                _currentTradingDateVn,
                _tradesToday,
                MaxTradesPerDay,
                _consecutiveLosses,
                MaxConsecutiveLosses,
                _dailyRealizedProfit,
                _protection.IsLossHalted || _protection.IsTargetLocked || _protection.IsHardCapHit);
        }

        protected override void OnTick()
        {
            var utcNow = EnsureUtc(Server.Time);
            EnsureCurrentTradingDay(utcNow);
            EnsureTrackedPositionsSynced();

            if (EvaluateDailyProtection(utcNow))
            {
                if (_protection.IsLossHalted)
                    CloseAllManagedPositions(utcNow, "DAILY_PDLL_KILL_SWITCH");
                else if (_protection.IsHardCapHit)
                    CloseAllManagedPositions(utcNow, "DAILY_HARD_PROFIT_CAP");
                else if (_protection.IsGreenDayFloorHit)
                    CloseAllManagedPositions(utcNow, "GREEN_DAY_FLOOR_LOCK");

                RefreshChartVisuals(utcNow, force: false);
                return;
            }

            if (HardCloseAtSessionEnd && HandleSessionEndPositions(utcNow))
            {
                RefreshChartVisuals(utcNow, force: false);
                return;
            }

            ManageOpenPositionsOnTick(utcNow);
            RefreshChartVisuals(utcNow, force: false);
        }

        protected override void OnBarClosed()
        {
            var utcNow = EnsureUtc(Server.Time);
            EnsureCurrentTradingDay(utcNow);
            EnsureTrackedPositionsSynced();

            if (EvaluateDailyProtection(utcNow))
            {
                if (_protection.IsLossHalted)
                    CloseAllManagedPositions(utcNow, "DAILY_PDLL_KILL_SWITCH");
                else if (_protection.IsHardCapHit)
                    CloseAllManagedPositions(utcNow, "DAILY_HARD_PROFIT_CAP");
                else if (_protection.IsGreenDayFloorHit)
                    CloseAllManagedPositions(utcNow, "GREEN_DAY_FLOOR_LOCK");
                RefreshChartVisuals(utcNow, force: true);
                return;
            }

            if (HardCloseAtSessionEnd && HandleSessionEndPositions(utcNow))
            {
                RefreshChartVisuals(utcNow, force: true);
                return;
            }

            int closedOffset = ResolveClosedBarOffset(utcNow);
            if (Bars.Count <= closedOffset)
                return;

            DateTime closedBarOpenUtc = EnsureUtc(Bars.OpenTimes.Last(closedOffset));
            if (closedBarOpenUtc <= _lastProcessedClosedBarOpenUtc)
                return;
            _lastProcessedClosedBarOpenUtc = closedBarOpenUtc;

            if (_barsSinceLastTrade < 1_000_000)
                _barsSinceLastTrade++;

            if (!IsPrimaryAtrReady(closedOffset, out double m5Atr))
                return;

            var p = BuildParamsSnapshot();
            ManageTrailingStopsOnClosedBar(utcNow, closedOffset, m5Atr, p);

            DateTime closedBarCloseUtc = _primaryDuration > TimeSpan.Zero ? closedBarOpenUtc + _primaryDuration : utcNow;
            if (!IsHtfReady(_h1Bars, _h1Atr, closedBarCloseUtc, _h1Duration, H1EmaPeriod + 5, out int closedH1Idx, out _) ||
                !IsHtfReady(_m15Bars, _m15Atr, closedBarCloseUtc, _m15Duration, AtrPeriod + 15, out int closedM15Idx, out _))
            {
                return;
            }

            int h1Take = Math.Min(closedH1Idx + 1, Math.Max(H1EmaPeriod + 20, 120));
            var closedH1Bars = CollectClosedBarsRange(_h1Bars, closedH1Idx - h1Take + 1, closedH1Idx);

            int m15Take = Math.Min(closedM15Idx + 1, Math.Max(MaxZoneAgeBarsM15 + 30, 260));
            var closedM15Bars = CollectClosedBarsRange(_m15Bars, closedM15Idx - m15Take + 1, closedM15Idx);

            int m5Take = Math.Min(Bars.Count - closedOffset, Math.Max(MaxZoneAgeBarsM5 + 30, 220));
            var closedM5Bars = CollectClosedBars(Bars, closedOffset, m5Take);

            _lastH1Bias = SndScalpingStrategyCore.EvaluateH1Bias(closedH1Bars, p);
            _lastActiveZones = SndScalpingStrategyCore.BuildActiveZoneInventory(
                closedM15Bars,
                closedM5Bars,
                _lastH1Bias,
                _tradedZoneIds,
                p);

            RefreshChartVisuals(utcNow, force: true);

            var openPositions = Positions.FindAll(_effectiveLabel, SymbolName);
            if (IsNewEntryBlocked(utcNow, openPositions))
                return;

            double quoteEntry = Symbol.Ask;
            var signal = SndScalpingStrategyCore.EvaluateM5Trigger(
                closedM5Bars,
                _lastActiveZones,
                _lastH1Bias,
                m5Atr,
                quoteEntry,
                Symbol.Bid,
                Symbol.Ask,
                p);

            if (signal == null && EnableBaseBreakoutSetup)
            {
                signal = SndScalpingStrategyCore.TryEvaluateBaseBreakout(
                    closedM5Bars,
                    _lastH1Bias,
                    m5Atr,
                    Symbol.Bid,
                    Symbol.Ask,
                    p);
            }

            if (signal != null)
            {
                if (openPositions.Length > 0 && openPositions[0].TradeType != signal.Direction)
                    return;
                TryExecuteSignal(signal, m5Atr, p);
            }
        }

        #region Startup Recovery & Daily Accounting

        private SndStrategyParams BuildParamsSnapshot()
        {
            return new SndStrategyParams
            {
                SessionStartHourVn = SessionStartHourVn,
                SessionEndHourVn = SessionEndHourVn,
                EntryCutoffMinutesBeforeEnd = EntryCutoffMinutesBeforeEnd,
                HardCloseAtSessionEnd = HardCloseAtSessionEnd,
                EnableH1BiasFilter = EnableH1BiasFilter,
                H1EmaPeriod = H1EmaPeriod,
                H1SwingLookback = H1SwingLookback,
                AllowH1ExtremeCounterTrend = AllowH1ExtremeCounterTrend,
                EnableTier1M15Zones = EnableTier1M15Zones,
                EnableTier2M5Zones = EnableTier2M5Zones,
                AtrPeriod = AtrPeriod,
                MaxBaseCandles = MaxBaseCandles,
                MaxBaseBodyAtr = MaxBaseBodyAtr,
                MinZoneWidthAtr = MinZoneWidthAtr,
                MaxZoneWidthAtr = MaxZoneWidthAtr,
                MinDepartureBodyAtr = MinDepartureBodyAtr,
                MinDepartureBodyRatio = MinDepartureBodyRatio,
                RequireFvg = RequireFvg,
                RequireBos = RequireBos,
                BosLookbackBars = BosLookbackBars,
                MaxZoneTouches = MaxZoneTouches,
                MaxZoneAgeBarsM15 = MaxZoneAgeBarsM15,
                MaxZoneAgeBarsM5 = MaxZoneAgeBarsM5,
                EnableEngulfingTrigger = EnableEngulfingTrigger,
                EnableRejectionTrigger = EnableRejectionTrigger,
                EnableMicroChochTrigger = EnableMicroChochTrigger,
                MinTriggerBodyRatio = MinTriggerBodyRatio,
                MinRejectionWickRatio = MinRejectionWickRatio,
                MaxClosePositionInRange = MaxClosePositionInRange,
                MicroChochLookbackBars = MicroChochLookbackBars,
                ZoneTouchToleranceAtr = ZoneTouchToleranceAtr,
                MaxEntryDistanceZoneMult = MaxEntryDistanceZoneMult,
                MaxSpreadAtr = MaxSpreadAtr,
                MaxAbsoluteSpreadPrice = MaxAbsoluteSpreadPrice,
                SlBufferAtr = SlBufferAtr,
                MinSlPrice = MinSlPrice,
                MaxSlAtr = MaxSlAtr,
                TargetRR = TargetRR,
                PartialCloseRR = PartialCloseRR,
                PartialClosePercent = PartialClosePercent,
                BreakevenTriggerRR = BreakevenTriggerRR,
                BreakevenBufferTicks = BreakevenBufferTicks,
                TrailingTriggerRR = TrailingTriggerRR,
                TrailingLookbackBars = TrailingLookbackBars,
                RiskPercent = RiskPercent,
                MaxTradesPerDay = MaxTradesPerDay,
                MaxConcurrentPositions = MaxConcurrentPositions,
                MaxConsecutiveLosses = MaxConsecutiveLosses,
                MinBarsBetweenTrades = MinBarsBetweenTrades,
                DailyProfitTargetPercent = DailyProfitTargetPercent,
                DailyHardProfitCapPercent = DailyHardProfitCapPercent,
                EnableGreenDayProtection = EnableGreenDayProtection,
                GreenDayTriggerPercent = GreenDayTriggerPercent,
                GreenDayFloorPercent = GreenDayFloorPercent,
                MaxDailyLossPercent = MaxDailyLossPercent,
                BotLabel = _effectiveLabel,
                EnableChartVisuals = EnableChartVisuals,
                MaxDisplayedZones = MaxDisplayedZones,
                ShowHudAtTopRight = ShowHudAtTopRight,
                EnableBreakerFlipZones = EnableBreakerFlipZones,
                EnableBaseBreakoutSetup = EnableBaseBreakoutSetup,
                CompressionBars = CompressionBars,
                CompressionMaxBarAtr = CompressionMaxBarAtr,
                CompressionMinBreakoutAtr = CompressionMinBreakoutAtr,
                EnableBreakevenPyramidAddon = EnableBreakevenPyramidAddon,
                EnableProfitCushionScaling = EnableProfitCushionScaling,
                StartingAccountBalance = StartingAccountBalance,
                ProfitCushionThresholdPercent = ProfitCushionThresholdPercent,
                CushionRiskPercent = CushionRiskPercent,
                EnableSmartSessionEndRunner = EnableSmartSessionEndRunner,
                SmartRunnerMinProfitR = SmartRunnerMinProfitR,
                SmartRunnerLockR = SmartRunnerLockR,
                RunnerHardCloseHourVn = RunnerHardCloseHourVn
            };
        }

        private void RecoverStateOnStart(DateTime utcNow)
        {
            _countedPositionIdsToday.Clear();
            _trackedPositions.Clear();
            _tradedZoneIds.Clear();

            var seenEntryTimes = new HashSet<DateTime>();
            double realizedToday = 0.0;
            var closedPositionsToday = new List<(DateTime CloseTimeUtc, double NetProfit, bool HadPartialOrBe)>();
            DateTime latestEntryUtc = DateTime.MinValue;

            var posDeals = new Dictionary<int, List<HistoricalTrade>>();
            foreach (var deal in History)
            {
                if (!string.Equals(deal.SymbolName, SymbolName, StringComparison.Ordinal) ||
                    !string.Equals(deal.Label, _effectiveLabel, StringComparison.Ordinal))
                    continue;

                DateTime dealEntryUtc = EnsureUtc(deal.EntryTime);
                if (dealEntryUtc > latestEntryUtc)
                    latestEntryUtc = dealEntryUtc;

                string zid = ParseZoneIdFromComment(deal.Comment);
                if (!string.IsNullOrEmpty(zid))
                    _tradedZoneIds.Add(zid);

                DateTime closeUtc = EnsureUtc(deal.ClosingTime);
                if (closeUtc < _tradingDayStartUtc)
                    continue;

                realizedToday += deal.NetProfit;
                if (!posDeals.TryGetValue(deal.PositionId, out var list))
                {
                    list = new List<HistoricalTrade>();
                    posDeals[deal.PositionId] = list;
                }
                list.Add(deal);
            }

            foreach (var kv in posDeals)
            {
                DateTime entryTime = DateTime.MaxValue;
                DateTime closeTime = DateTime.MinValue;
                double totalNet = 0.0;
                foreach (var d in kv.Value)
                {
                    DateTime et = EnsureUtc(d.EntryTime);
                    DateTime ct = EnsureUtc(d.ClosingTime);
                    if (et < entryTime) entryTime = et;
                    if (ct > closeTime) closeTime = ct;
                    totalNet += d.NetProfit;
                }

                if (entryTime >= _tradingDayStartUtc)
                {
                    _countedPositionIdsToday.Add(kv.Key);
                    if (seenEntryTimes.Add(entryTime))
                        _tradesToday++;
                }

                closedPositionsToday.Add((closeTime, totalNet, kv.Value.Count > 1));
            }

            closedPositionsToday.Sort((a, b) => a.CloseTimeUtc.CompareTo(b.CloseTimeUtc));
            _consecutiveLosses = 0;
            foreach (var item in closedPositionsToday)
            {
                if (item.NetProfit < 0.0 && !item.HadPartialOrBe)
                    _consecutiveLosses++;
                else if (item.NetProfit > 0.0 || item.HadPartialOrBe)
                    _consecutiveLosses = 0;
            }

            var openPositions = Positions.FindAll(_effectiveLabel, SymbolName);
            double openNet = 0.0;
            foreach (var pos in openPositions)
            {
                openNet += pos.NetProfit;
                DateTime et = EnsureUtc(pos.EntryTime);
                if (et > latestEntryUtc)
                    latestEntryUtc = et;
                if (et >= _tradingDayStartUtc && !_countedPositionIdsToday.Contains(pos.Id))
                {
                    _countedPositionIdsToday.Add(pos.Id);
                    if (seenEntryTimes.Add(et))
                        _tradesToday++;
                }
                string zid = ParseZoneIdFromComment(pos.Comment);
                if (!string.IsNullOrEmpty(zid))
                    _tradedZoneIds.Add(zid);
                EnsureTrackedPosition(pos);
            }

            _dailyRealizedProfit = realizedToday;
            _dayStartEquity = Math.Max(1.0, Account.Equity - (realizedToday + openNet));
            _protection = new DailyProtectionState();
            _barsSinceLastTrade = (latestEntryUtc > DateTime.MinValue && _primaryDuration > TimeSpan.Zero)
                ? Math.Max(0, (int)Math.Floor((utcNow - latestEntryUtc).TotalSeconds / _primaryDuration.TotalSeconds))
                : 9999;

            Print("[INIT] {0} v1.0.0 | VnDate={1:yyyy-MM-dd} | DayStartEq={2:F2} | Trades={3} | Open={4}",
                _effectiveLabel, _currentTradingDateVn, _dayStartEquity, _tradesToday, openPositions.Length);
        }

        private void EnsureCurrentTradingDay(DateTime utcNow)
        {
            var bounds = SndScalpingStrategyCore.GetVietnamTradingDayBoundsUtc(utcNow);
            if (bounds.TradingDateVn <= _currentTradingDateVn)
                return;

            _currentTradingDateVn = bounds.TradingDateVn;
            _tradingDayStartUtc = bounds.DayStartUtc;
            _dayStartEquity = Account.Equity;
            _dailyRealizedProfit = 0.0;
            _tradesToday = 0;
            _consecutiveLosses = 0;
            _protection = new DailyProtectionState();
            _countedPositionIdsToday.Clear();

            Print("[NEW_DAY] VnDate={0:yyyy-MM-dd} | DayStartEq={1:F2}", _currentTradingDateVn, _dayStartEquity);
        }

        private void EnsureTrackedPositionsSynced()
        {
            var openPositions = Positions.FindAll(_effectiveLabel, SymbolName);
            var openIds = new HashSet<int>();
            foreach (var pos in openPositions)
            {
                openIds.Add(pos.Id);
                EnsureTrackedPosition(pos);
            }

            var stale = new List<int>();
            foreach (var id in _trackedPositions.Keys)
            {
                if (!openIds.Contains(id))
                    stale.Add(id);
            }
            foreach (var id in stale)
                _trackedPositions.Remove(id);
        }

        private void EnsureTrackedPosition(Position pos)
        {
            if (_trackedPositions.TryGetValue(pos.Id, out var existing))
            {
                existing.KnownVolume = pos.VolumeInUnits;
                return;
            }

            double risk = pos.StopLoss.HasValue ? Math.Abs(pos.EntryPrice - pos.StopLoss.Value) : 0.0;
            ParseCommentMetadata(pos.Comment, out ZoneTier tier, out M5TriggerKind trig, out string zoneId, out double parsedR);
            if (parsedR > 0.0)
                risk = parsedR;

            _trackedPositions[pos.Id] = new TrackedPositionState
            {
                PositionId = pos.Id,
                ZoneTier = tier,
                TriggerKind = trig,
                ZoneId = zoneId,
                InitialRiskPrice = risk,
                TargetPrice = pos.TakeProfit ?? 0.0,
                KnownVolume = pos.VolumeInUnits,
                LastModifyAttemptUtc = DateTime.MinValue,
                LastCloseAttemptUtc = DateTime.MinValue
            };
        }

        private double ComputeDailyFloatingProfit()
        {
            double floating = 0.0;
            foreach (var pos in Positions.FindAll(_effectiveLabel, SymbolName))
                floating += pos.NetProfit;
            return floating;
        }

        private double ComputeDailyRealizedProfitFromHistory()
        {
            double realized = 0.0;
            foreach (var deal in History)
            {
                if (!string.Equals(deal.SymbolName, SymbolName, StringComparison.Ordinal) ||
                    !string.Equals(deal.Label, _effectiveLabel, StringComparison.Ordinal))
                    continue;
                if (EnsureUtc(deal.ClosingTime) >= _tradingDayStartUtc)
                    realized += deal.NetProfit;
            }
            return realized;
        }

        private bool EvaluateDailyProtection(DateTime utcNow)
        {
            if (_protection.IsLossHalted || _protection.IsHardCapHit || _protection.IsGreenDayFloorHit)
                return true;

            double floating = ComputeDailyFloatingProfit();
            var next = SndScalpingStrategyCore.EvaluateDailyProtectionState(
                _dayStartEquity,
                _dailyRealizedProfit,
                floating,
                _protection.IsGreenDayArmed,
                BuildParamsSnapshot());

            if (next.IsLossHalted && !_protection.IsLossHalted)
                Print("[KILL_SWITCH] Daily loss limit hit at {0:HH:mm:ss} UTC | DailyPnL={1:F2}%", utcNow, next.TotalPnlPercent);
            if (next.IsHardCapHit && !_protection.IsHardCapHit)
                Print("[HARD_CAP] Daily hard profit cap hit at {0:HH:mm:ss} UTC | DailyPnL={1:F2}%", utcNow, next.TotalPnlPercent);
            if (next.IsGreenDayFloorHit && !_protection.IsGreenDayFloorHit)
                Print("[GREEN_LOCK] Green-Day Protection floor triggered at {0:HH:mm:ss} UTC | DailyPnL={1:F2}%", utcNow, next.TotalPnlPercent);
            if (next.IsTargetLocked && !_protection.IsTargetLocked)
                Print("[TARGET_LOCK] Daily profit target reached at {0:HH:mm:ss} UTC | Realized={1:F2}%", utcNow, next.RealizedPnlPercent);

            _protection = next;
            return _protection.IsLossHalted || _protection.IsHardCapHit || _protection.IsGreenDayFloorHit;
        }

        private bool HandleSessionEndPositions(DateTime utcNow)
        {
            if (!EnableSmartSessionEndRunner)
            {
                if (SndScalpingStrategyCore.IsSessionHardCloseTimeUtc(utcNow, SessionStartHourVn, SessionEndHourVn))
                {
                    CloseAllManagedPositions(utcNow, "VN_1900_SESSION_CLOSE");
                    return true;
                }
                return false;
            }

            if (SndScalpingStrategyCore.IsSmartRunnerHardCloseTimeUtc(utcNow, SessionStartHourVn, RunnerHardCloseHourVn))
            {
                CloseAllManagedPositions(utcNow, "VN_RUNNER_HARD_CLOSE");
                return true;
            }

            if (!SndScalpingStrategyCore.IsSessionHardCloseTimeUtc(utcNow, SessionStartHourVn, SessionEndHourVn))
                return false;

            if (!Symbol.MarketHours.IsOpened())
                return false;

            foreach (var pos in Positions.FindAll(_effectiveLabel, SymbolName))
            {
                if (!_trackedPositions.TryGetValue(pos.Id, out var state) || state.InitialRiskPrice <= 0.0)
                {
                    ClosePosition(pos);
                    continue;
                }

                double profitDist = pos.TradeType == TradeType.Buy
                    ? Symbol.Bid - pos.EntryPrice
                    : pos.EntryPrice - Symbol.Ask;
                double currentR = profitDist / state.InitialRiskPrice;

                if (currentR < SmartRunnerMinProfitR)
                {
                    if (utcNow - state.LastCloseAttemptUtc >= ActionRetryCooldown)
                    {
                        state.LastCloseAttemptUtc = utcNow;
                        var res = ClosePosition(pos);
                        if (res.IsSuccessful)
                            Print("[SMART_CLOSE] Pos#{0} closed at {1:F2}R < {2:F2}R", pos.Id, currentR, SmartRunnerMinProfitR);
                    }
                }
                else
                {
                    double lockPrice = pos.TradeType == TradeType.Buy
                        ? pos.EntryPrice + (SmartRunnerLockR * state.InitialRiskPrice)
                        : pos.EntryPrice - (SmartRunnerLockR * state.InitialRiskPrice);
                    lockPrice = AlignPriceToTick(lockPrice);

                    bool needsLock = !pos.StopLoss.HasValue || (pos.TradeType == TradeType.Buy
                        ? pos.StopLoss.Value < lockPrice - (Symbol.TickSize * 0.5)
                        : pos.StopLoss.Value > lockPrice + (Symbol.TickSize * 0.5));
                    bool validSide = pos.TradeType == TradeType.Buy ? lockPrice < Symbol.Bid : lockPrice > Symbol.Ask;

                    if (needsLock && validSide && utcNow - state.LastModifyAttemptUtc >= ActionRetryCooldown)
                    {
                        state.LastModifyAttemptUtc = utcNow;
                        var res = pos.ModifyStopLossPrice(lockPrice);
                        if (res.IsSuccessful)
                        {
                            state.BreakevenMoved = true;
                            Print("[SMART_LOCK] Pos#{0} SL locked at +{1:F2}R ({2})", pos.Id, SmartRunnerLockR, FormatPrice(lockPrice));
                        }
                    }
                }
            }

            return false;
        }

        private bool IsNewEntryBlocked(DateTime utcNow, Position[] openPositions)
        {
            if (_protection.IsLossHalted || _protection.IsTargetLocked || _protection.IsHardCapHit || _protection.IsGreenDayFloorHit)
                return true;

            int openCount = openPositions != null ? openPositions.Length : 0;
            int maxAllowed = Math.Max(1, MaxConcurrentPositions);
            if (openCount >= maxAllowed)
            {
                bool allowPyramid = EnableBreakevenPyramidAddon && openCount < maxAllowed + 1;
                if (allowPyramid && openPositions != null)
                {
                    foreach (var pos in openPositions)
                    {
                        if (!_trackedPositions.TryGetValue(pos.Id, out var st) || !st.BreakevenMoved)
                        {
                            allowPyramid = false;
                            break;
                        }
                    }
                }
                if (!allowPyramid)
                    return true;
            }

            if (_tradesToday >= MaxTradesPerDay)
                return true;
            if (MinBarsBetweenTrades > 0 && _barsSinceLastTrade < MinBarsBetweenTrades)
                return true;
            if (_consecutiveLosses >= MaxConsecutiveLosses)
                return true;
            if (!SndScalpingStrategyCore.IsWithinEntryWindowUtc(utcNow, SessionStartHourVn, SessionEndHourVn, EntryCutoffMinutesBeforeEnd, BlackoutStartHourVn, BlackoutEndHourVn))
                return true;
            if (!Symbol.MarketHours.IsOpened())
                return true;

            return false;
        }

        #endregion

        #region Position Events & Management

        private void OnPositionModified(PositionModifiedEventArgs args)
        {
            var pos = args?.Position;
            if (pos == null || !string.Equals(pos.Label, _effectiveLabel, StringComparison.Ordinal) ||
                !string.Equals(pos.SymbolName, SymbolName, StringComparison.Ordinal))
                return;

            if (_trackedPositions.TryGetValue(pos.Id, out var state))
            {
                if (pos.VolumeInUnits < state.KnownVolume - 1e-6)
                    state.PartialTaken = true;
                state.KnownVolume = pos.VolumeInUnits;
            }
        }

        private void OnPositionClosed(PositionClosedEventArgs args)
        {
            var pos = args?.Position;
            if (pos == null || !string.Equals(pos.Label, _effectiveLabel, StringComparison.Ordinal) ||
                !string.Equals(pos.SymbolName, SymbolName, StringComparison.Ordinal))
                return;

            _trackedPositions.TryGetValue(pos.Id, out var state);
            _trackedPositions.Remove(pos.Id);

            _dailyRealizedProfit = ComputeDailyRealizedProfitFromHistory();

            double totalNet = pos.NetProfit;
            int dealCount = 0;
            var matches = History.FindAll(_effectiveLabel, SymbolName);
            if (matches != null)
            {
                double sum = 0.0;
                foreach (var d in matches)
                {
                    if (d.PositionId == pos.Id)
                    {
                        sum += d.NetProfit;
                        dealCount++;
                    }
                }
                if (dealCount > 0)
                    totalNet = sum;
            }

            bool hadPartialOrBe = (state != null && (state.PartialTaken || state.BreakevenMoved)) || dealCount > 1;
            if (totalNet < 0.0 && !hadPartialOrBe)
                _consecutiveLosses++;
            else if (totalNet > 0.0 || hadPartialOrBe)
                _consecutiveLosses = 0;

            Print("[CLOSED] Pos#{0} {1} | Reason={2} | Net={3:F2} | DailyRealized={4:F2} | ConsecLoss={5}",
                pos.Id, pos.TradeType, args.Reason, totalNet, _dailyRealizedProfit, _consecutiveLosses);
        }

        private void ManageOpenPositionsOnTick(DateTime utcNow)
        {
            var openPositions = Positions.FindAll(_effectiveLabel, SymbolName);
            if (openPositions.Length == 0 || !Symbol.MarketHours.IsOpened())
                return;

            foreach (var pos in openPositions)
            {
                if (!_trackedPositions.TryGetValue(pos.Id, out var state) || state.InitialRiskPrice <= 0.0)
                    continue;

                double profitDist = pos.TradeType == TradeType.Buy
                    ? Symbol.Bid - pos.EntryPrice
                    : pos.EntryPrice - Symbol.Ask;

                if (!double.IsFinite(profitDist))
                    continue;

                state.MaxFavorableR = Math.Max(state.MaxFavorableR, profitDist / state.InitialRiskPrice);

                if (PartialClosePercent > 0.0 && !state.PartialTaken && !state.PartialUnsplittable &&
                    profitDist >= PartialCloseRR * state.InitialRiskPrice)
                {
                    double closeVol = Symbol.NormalizeVolumeInUnits(pos.VolumeInUnits * (PartialClosePercent / 100.0), RoundingMode.Down);
                    double remVol = pos.VolumeInUnits - closeVol;

                    if (closeVol < Symbol.VolumeInUnitsMin || remVol < Symbol.VolumeInUnitsMin)
                    {
                        state.PartialUnsplittable = true;
                    }
                    else if (utcNow - state.LastCloseAttemptUtc >= ActionRetryCooldown)
                    {
                        state.LastCloseAttemptUtc = utcNow;
                        var res = ClosePosition(pos, closeVol);
                        if (res.IsSuccessful)
                        {
                            state.PartialTaken = true;
                            state.KnownVolume = pos.VolumeInUnits;
                            _dailyRealizedProfit = ComputeDailyRealizedProfitFromHistory();
                            Print("[PARTIAL] Pos#{0} closed {1:F2}u at +{2:F2}R", pos.Id, closeVol, profitDist / state.InitialRiskPrice);
                        }
                    }
                }

                if (BreakevenTriggerRR > 0.0 && !state.BreakevenMoved &&
                    profitDist >= BreakevenTriggerRR * state.InitialRiskPrice)
                {
                    double rawBe = pos.TradeType == TradeType.Buy
                        ? pos.EntryPrice + (BreakevenBufferTicks * Symbol.TickSize)
                        : pos.EntryPrice - (BreakevenBufferTicks * Symbol.TickSize);
                    double bePrice = AlignPriceToTick(rawBe);

                    bool alreadyAtOrBetter = pos.StopLoss.HasValue && (pos.TradeType == TradeType.Buy
                        ? pos.StopLoss.Value >= bePrice - (Symbol.TickSize * 0.5)
                        : pos.StopLoss.Value <= bePrice + (Symbol.TickSize * 0.5));

                    if (alreadyAtOrBetter)
                    {
                        state.BreakevenMoved = true;
                        continue;
                    }

                    bool validSide = pos.TradeType == TradeType.Buy ? bePrice < Symbol.Bid : bePrice > Symbol.Ask;
                    if (validSide && utcNow - state.LastModifyAttemptUtc >= ActionRetryCooldown)
                    {
                        state.LastModifyAttemptUtc = utcNow;
                        var res = pos.ModifyStopLossPrice(bePrice);
                        if (res.IsSuccessful)
                        {
                            state.BreakevenMoved = true;
                            Print("[BREAKEVEN] Pos#{0} SL -> {1}", pos.Id, FormatPrice(bePrice));
                        }
                    }
                }
            }
        }

        private void ManageTrailingStopsOnClosedBar(DateTime utcNow, int closedOffset, double atr, SndStrategyParams p)
        {
            if (p.TrailingTriggerRR <= 0.0 || Bars.Count <= closedOffset || !Symbol.MarketHours.IsOpened())
                return;

            var openPositions = Positions.FindAll(_effectiveLabel, SymbolName);
            if (openPositions.Length == 0)
                return;

            int closedBarIdx = Bars.Count - 1 - closedOffset;
            var closedBar = ToBarSnapshot(Bars, closedBarIdx);
            int lookback = Math.Max(1, p.TrailingLookbackBars);
            var trailBars = CollectClosedBars(Bars, closedOffset, lookback);

            foreach (var pos in openPositions)
            {
                if (!_trackedPositions.TryGetValue(pos.Id, out var state) || state.InitialRiskPrice <= 0.0)
                    continue;

                double barFavDist = pos.TradeType == TradeType.Buy
                    ? closedBar.High - pos.EntryPrice
                    : pos.EntryPrice - closedBar.Low;
                if (double.IsFinite(barFavDist))
                    state.MaxFavorableR = Math.Max(state.MaxFavorableR, barFavDist / state.InitialRiskPrice);

                if (SndScalpingStrategyCore.TryComputeTrailingStop(
                        pos.TradeType,
                        pos.EntryPrice,
                        pos.StopLoss ?? 0.0,
                        state.InitialRiskPrice,
                        state.MaxFavorableR,
                        closedBar.Close,
                        Symbol.Bid,
                        Symbol.Ask,
                        trailBars,
                        atr,
                        Symbol.TickSize,
                        p,
                        out double newSl))
                {
                    if (utcNow - state.LastModifyAttemptUtc < ActionRetryCooldown)
                        continue;

                    state.LastModifyAttemptUtc = utcNow;
                    var res = pos.ModifyStopLossPrice(newSl);
                    if (res.IsSuccessful)
                    {
                        bool isBeOrBetter = pos.TradeType == TradeType.Buy ? newSl >= pos.EntryPrice : newSl <= pos.EntryPrice;
                        if (isBeOrBetter)
                            state.BreakevenMoved = true;
                        Print("[TRAIL] Pos#{0} SL -> {1} (PeakR={2:F2})", pos.Id, FormatPrice(newSl), state.MaxFavorableR);
                    }
                }
            }
        }

        private void CloseAllManagedPositions(DateTime utcNow, string reason)
        {
            if (!Symbol.MarketHours.IsOpened())
                return;

            foreach (var pos in Positions.FindAll(_effectiveLabel, SymbolName))
            {
                _trackedPositions.TryGetValue(pos.Id, out var state);
                if (state != null && utcNow - state.LastCloseAttemptUtc < ActionRetryCooldown)
                    continue;
                if (state != null)
                    state.LastCloseAttemptUtc = utcNow;

                var res = ClosePosition(pos);
                if (res.IsSuccessful)
                    Print("[FORCE_CLOSE] Pos#{0} ({1})", pos.Id, reason);
            }
        }

        #endregion

        #region Execution & Bar Helpers

        private void TryExecuteSignal(M5TriggerSignal signal, double m5Atr, SndStrategyParams p)
        {
            if (!SndScalpingStrategyCore.PassesSpreadGate(Symbol.Ask, Symbol.Bid, m5Atr, MaxSpreadAtr, MaxAbsoluteSpreadPrice, out double spread))
            {
                Print("[SKIP_SPREAD] {0} {1} spread={2:F3}", signal.TriggerKind, signal.Direction, spread);
                return;
            }

            double effectiveRisk = SndScalpingStrategyCore.GetEffectiveRiskPercent(Account.Balance, p);
            double actualEntry = signal.Direction == TradeType.Buy ? Symbol.Ask : Symbol.Bid;
            var sizing = SndScalpingStrategyCore.CalculateOrderSizing(
                signal.Direction,
                actualEntry,
                signal.RawStopLossPrice,
                m5Atr,
                MinSlPrice,
                MaxSlAtr,
                TargetRR,
                Account.Balance,
                effectiveRisk,
                Symbol.PipSize,
                Symbol.PipValue,
                Symbol.TickSize,
                Symbol.VolumeInUnitsMin,
                Symbol.VolumeInUnitsMax,
                Symbol.VolumeInUnitsStep,
                Account.FreeMargin,
                v => Symbol.NormalizeVolumeInUnits(v, RoundingMode.Down),
                (dir, vol) => Symbol.GetEstimatedMargin(dir, vol),
                signal.ZoneTier,
                signal.TriggerKind,
                signal.ZoneId);

            if (!sizing.IsValid)
            {
                Print("[SKIP_SIZING] {0} {1}: {2}", signal.TriggerKind, signal.Direction, sizing.RejectionReason);
                return;
            }

            var result = ExecuteMarketOrder(
                signal.Direction,
                SymbolName,
                sizing.VolumeInUnits,
                _effectiveLabel,
                sizing.SlPips,
                sizing.TpPips,
                sizing.Comment);

            if (!result.IsSuccessful || result.Position == null)
            {
                Print("[ORDER_FAIL] {0} {1} Error={2}", signal.TriggerKind, signal.Direction, result.Error);
                return;
            }

            var pos = result.Position;
            _barsSinceLastTrade = 0;
            if (_countedPositionIdsToday.Add(pos.Id))
                _tradesToday++;
            if (!string.IsNullOrEmpty(signal.ZoneId))
                _tradedZoneIds.Add(signal.ZoneId);

            double actualSl = pos.StopLoss ?? sizing.StopLossPrice;
            double actualRisk = Math.Abs(pos.EntryPrice - actualSl);
            _trackedPositions[pos.Id] = new TrackedPositionState
            {
                PositionId = pos.Id,
                ZoneTier = signal.ZoneTier,
                TriggerKind = signal.TriggerKind,
                ZoneId = signal.ZoneId,
                InitialRiskPrice = actualRisk,
                TargetPrice = pos.TakeProfit ?? sizing.TakeProfitPrice,
                KnownVolume = pos.VolumeInUnits,
                LastModifyAttemptUtc = DateTime.MinValue,
                LastCloseAttemptUtc = DateTime.MinValue
            };

            Print("[EXEC] Pos#{0} {1}/{2} {3} | Vol={4:F0} | Entry={5} | SL={6} | TP={7} | {8}",
                pos.Id, signal.ZoneTier, signal.TriggerKind, pos.TradeType, pos.VolumeInUnits,
                FormatPrice(pos.EntryPrice), FormatPrice(actualSl),
                FormatPrice(pos.TakeProfit ?? sizing.TakeProfitPrice), signal.Reason);
        }

        private bool IsPrimaryAtrReady(int closedOffset, out double atr)
        {
            atr = 0.0;
            if (Bars.Count < closedOffset + AtrPeriod + 4)
                return false;
            atr = _m5Atr.Result.Last(closedOffset);
            return double.IsFinite(atr) && atr > 0.0;
        }

        private static bool IsHtfReady(
            Bars bars,
            AverageTrueRange atrInd,
            DateTime barCloseUtc,
            TimeSpan htfDuration,
            int minBars,
            out int closedIdx,
            out double atrVal)
        {
            atrVal = 0.0;
            closedIdx = SndScalpingStrategyCore.FindLastClosedHtfIndex(bars.OpenTimes, bars.Count, barCloseUtc, htfDuration);
            if (closedIdx < minBars)
                return false;
            atrVal = atrInd.Result[closedIdx];
            return double.IsFinite(atrVal) && atrVal > 0.0;
        }

        private int ResolveClosedBarOffset(DateTime utcNow)
        {
            if (Bars.Count == 0)
                return 1;
            return SndScalpingStrategyCore.ResolveLastClosedBarOffset(EnsureUtc(Bars.OpenTimes.Last(0)), utcNow, _primaryDuration);
        }

        private static List<BarSnapshot> CollectClosedBars(Bars bars, int closedOffset, int maxCount)
        {
            int endIdx = bars.Count - 1 - closedOffset;
            int startIdx = Math.Max(0, endIdx - maxCount + 1);
            return CollectClosedBarsRange(bars, startIdx, endIdx);
        }

        private static List<BarSnapshot> CollectClosedBarsRange(Bars bars, int startIdx, int endIdx)
        {
            var list = new List<BarSnapshot>();
            if (bars == null || endIdx < startIdx || startIdx < 0)
                return list;
            for (int i = startIdx; i <= endIdx && i < bars.Count; i++)
                list.Add(ToBarSnapshot(bars, i));
            return list;
        }

        private static BarSnapshot ToBarSnapshot(Bars bars, int idx)
        {
            return new BarSnapshot
            {
                OpenTimeUtc = EnsureUtc(bars.OpenTimes[idx]),
                Open = bars.OpenPrices[idx],
                High = bars.HighPrices[idx],
                Low = bars.LowPrices[idx],
                Close = bars.ClosePrices[idx],
                TickVolume = bars.TickVolumes[idx]
            };
        }

        private static string ParseZoneIdFromComment(string comment)
        {
            ParseCommentMetadata(comment, out _, out _, out string zoneId, out _);
            return zoneId;
        }

        private static void ParseCommentMetadata(
            string comment,
            out ZoneTier tier,
            out M5TriggerKind trig,
            out string zoneId,
            out double riskPrice)
        {
            tier = ZoneTier.M15Primary;
            trig = M5TriggerKind.None;
            zoneId = string.Empty;
            riskPrice = 0.0;
            if (string.IsNullOrWhiteSpace(comment))
                return;

            string[] parts = comment.Split('|');
            if (parts.Length >= 1) Enum.TryParse(parts[0], true, out tier);
            if (parts.Length >= 2) Enum.TryParse(parts[1], true, out trig);
            if (parts.Length >= 3) zoneId = parts[2];
            if (parts.Length >= 4 && parts[3].StartsWith("R=", StringComparison.Ordinal))
            {
                double.TryParse(parts[3].Substring(2), NumberStyles.Float, CultureInfo.InvariantCulture, out riskPrice);
            }
        }

        private double AlignPriceToTick(double price)
        {
            double tick = Symbol.TickSize > 0.0 ? Symbol.TickSize : 0.01;
            return Math.Round(price / tick, MidpointRounding.AwayFromZero) * tick;
        }

        private string FormatPrice(double price)
        {
            return price.ToString("F" + Symbol.Digits.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        private static DateTime EnsureUtc(DateTime dt)
        {
            return dt.Kind == DateTimeKind.Utc ? dt : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        }

        #endregion

        #region On-Chart Visuals & Live FTMO HUD

        private void InitializeHud()
        {
            _hudText = new TextBlock
            {
                FontSize = 11,
                ForegroundColor = Color.WhiteSmoke,
                Margin = new Thickness(10, 8, 10, 8)
            };

            _hudBorder = new Border
            {
                Child = _hudText,
                BackgroundColor = Color.FromArgb(220, 18, 22, 28),
                BorderColor = Color.FromArgb(180, 70, 85, 105),
                BorderThickness = 1,
                CornerRadius = 4,
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = ShowHudAtTopRight ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                Margin = 12
            };

            Chart.AddControl(_hudBorder);
        }

        private void RefreshChartVisuals(DateTime utcNow, bool force)
        {
            if (!EnableChartVisuals)
                return;

            if (!force && (utcNow - _lastHudRefreshUtc).TotalSeconds < 1.0)
                return;
            _lastHudRefreshUtc = utcNow;

            if (_hudText != null)
            {
                DateTime vnNow = SndScalpingStrategyCore.GetVietnamTime(utcNow);
                string sessionStatus = _protection.IsLossHalted ? "HALTED (PDLL)"
                    : _protection.IsHardCapHit ? "LOCKED (HARD CAP)"
                    : _protection.IsGreenDayFloorHit ? "LOCKED (GREEN FLOOR)"
                    : _protection.IsTargetLocked ? "LOCKED (TARGET HIT)"
                    : SndScalpingStrategyCore.IsWithinEntryWindowUtc(utcNow, SessionStartHourVn, SessionEndHourVn, EntryCutoffMinutesBeforeEnd) ? "ACTIVE"
                    : "CLOSED / STANDBY";

                double totalPnlDollars = _dailyRealizedProfit + ComputeDailyFloatingProfit();
                double totalPnlPct = _dayStartEquity > 0.0 ? (totalPnlDollars / _dayStartEquity) * 100.0 : 0.0;

                _hudText.Text = string.Format(
                    CultureInfo.InvariantCulture,
                    "FTMO S&D Scalper ({0})\n" +
                    "VN Time: {1:HH:mm:ss} (UTC+7) | {2}\n" +
                    "H1 Bias: {3} | Active Zones: {4}\n" +
                    "Daily PnL: {5:+$#,##0.00;-$#,##0.00;$0.00} ({6:+0.00;-0.00;0.00}%)\n" +
                    "Caps: +{7:F2}% Soft / +{8:F2}% Hard / -{9:F2}% Loss\n" +
                    "Green Lock: {10} | Trades: {11}/{12}",
                    SymbolName,
                    vnNow,
                    sessionStatus,
                    _lastH1Bias.Direction,
                    _lastActiveZones.Count,
                    totalPnlDollars,
                    totalPnlPct,
                    DailyProfitTargetPercent,
                    DailyHardProfitCapPercent,
                    MaxDailyLossPercent,
                    _protection.IsGreenDayArmed ? $"ARMED (+{GreenDayFloorPercent:F2}%)" : "Standby",
                    _tradesToday,
                    MaxTradesPerDay);
            }

            if (!force)
                return;

            var desiredObjects = new HashSet<string>(StringComparer.Ordinal);
            DateTime rightEdge = Bars.Count > 0 ? EnsureUtc(Bars.OpenTimes.Last(0)).AddHours(4) : utcNow.AddHours(4);

            int count = Math.Min(MaxDisplayedZones, _lastActiveZones.Count);
            for (int i = 0; i < count; i++)
            {
                var z = _lastActiveZones[i];
                string rectName = _visualPrefix + ":Z:" + z.Id;
                string labelName = rectName + ":L";
                desiredObjects.Add(rectName);
                desiredObjects.Add(labelName);

                Color fill = z.IsDemand ? Color.FromArgb(45, 38, 198, 218) : Color.FromArgb(45, 239, 83, 80);
                Color border = z.IsDemand ? Color.FromArgb(200, 38, 198, 218) : Color.FromArgb(200, 239, 83, 80);

                var rect = Chart.DrawRectangle(rectName, z.ConfirmedAtUtc, z.Low, rightEdge, z.High, fill);
                rect.IsFilled = true;
                rect.IsInteractive = false;

                string borderName = rectName + ":B";
                desiredObjects.Add(borderName);
                var bRect = Chart.DrawRectangle(borderName, z.ConfirmedAtUtc, z.Low, rightEdge, z.High, border, 1, z.IsMitigated ? LineStyle.Lines : LineStyle.Solid);
                bRect.IsFilled = false;
                bRect.IsInteractive = false;

                string tag = (z.Tier == ZoneTier.M15Primary ? "M15 " : "M5 ") + (z.IsDemand ? "DEM" : "SUP") + (z.IsMitigated ? " (T)" : "");
                var txt = Chart.DrawText(labelName, tag, z.ConfirmedAtUtc, z.IsDemand ? z.Low : z.High, border);
                txt.IsInteractive = false;
            }

            var toRemove = new List<string>();
            foreach (var existing in _drawnChartObjects)
            {
                if (!desiredObjects.Contains(existing))
                    toRemove.Add(existing);
            }
            foreach (var rem in toRemove)
            {
                Chart.RemoveObject(rem);
                _drawnChartObjects.Remove(rem);
            }
            foreach (var d in desiredObjects)
                _drawnChartObjects.Add(d);
        }

        private void ClearAllChartVisuals()
        {
            foreach (var name in _drawnChartObjects)
                Chart.RemoveObject(name);
            _drawnChartObjects.Clear();

            if (_hudBorder != null)
            {
                Chart.RemoveControl(_hudBorder);
                _hudBorder = null;
                _hudText = null;
            }
        }

        #endregion
    }

    /// <summary>
    /// Pure deterministic strategy core shared 1:1 between live cBot, xUnit unit tests, and local backtester.
    /// </summary>
    public static class SndScalpingStrategyCore
    {
        #region Timezone & Schedule Helpers (Vietnam UTC+7)

        public static DateTime GetVietnamTime(DateTime utcNow)
        {
            var u = utcNow.Kind == DateTimeKind.Utc ? utcNow : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
            return u.AddHours(7);
        }

        public static (DateTime TradingDateVn, DateTime DayStartUtc) GetVietnamTradingDayBoundsUtc(DateTime utcNow)
        {
            DateTime vn = GetVietnamTime(utcNow);
            DateTime vnMidnight = new DateTime(vn.Year, vn.Month, vn.Day, 0, 0, 0, DateTimeKind.Unspecified);
            DateTime dayStartUtc = DateTime.SpecifyKind(vnMidnight.AddHours(-7), DateTimeKind.Utc);
            return (vn.Date, dayStartUtc);
        }

        public static bool IsWithinEntryWindowUtc(
            DateTime utcNow,
            int startHourVn,
            int endHourVn,
            int cutoffMinutesBeforeEnd,
            int blackoutStartHourVn = 0,
            int blackoutEndHourVn = 0)
        {
            if (utcNow.DayOfWeek == DayOfWeek.Saturday || utcNow.DayOfWeek == DayOfWeek.Sunday)
                return false;

            DateTime vn = GetVietnamTime(utcNow);
            TimeSpan tod = vn.TimeOfDay;
            TimeSpan start = TimeSpan.FromHours(Math.Clamp(startHourVn, 0, 23));
            TimeSpan end = TimeSpan.FromHours(Math.Clamp(endHourVn, 1, 24)) - TimeSpan.FromMinutes(Math.Max(0, cutoffMinutesBeforeEnd));
            if (tod < start || tod >= end)
                return false;

            if (blackoutStartHourVn != blackoutEndHourVn)
            {
                int hr = vn.Hour;
                bool inBlackout = blackoutStartHourVn < blackoutEndHourVn
                    ? (hr >= blackoutStartHourVn && hr < blackoutEndHourVn)
                    : (hr >= blackoutStartHourVn || hr < blackoutEndHourVn);
                if (inBlackout)
                    return false;
            }

            return true;
        }

        public static bool IsSessionHardCloseTimeUtc(DateTime utcNow, int startHourVn, int endHourVn)
        {
            if (utcNow.DayOfWeek == DayOfWeek.Saturday || utcNow.DayOfWeek == DayOfWeek.Sunday)
                return false;

            DateTime vn = GetVietnamTime(utcNow);
            TimeSpan tod = vn.TimeOfDay;
            TimeSpan end = TimeSpan.FromHours(Math.Clamp(endHourVn, 1, 24));
            TimeSpan start = TimeSpan.FromHours(Math.Clamp(startHourVn, 0, 23));
            return tod >= end || tod < start;
        }

        public static bool IsSmartRunnerHardCloseTimeUtc(DateTime utcNow, int startHourVn, int runnerHardCloseHourVn)
        {
            if (utcNow.DayOfWeek == DayOfWeek.Saturday || utcNow.DayOfWeek == DayOfWeek.Sunday)
                return false;

            DateTime vn = GetVietnamTime(utcNow);
            TimeSpan tod = vn.TimeOfDay;
            TimeSpan end = TimeSpan.FromHours(Math.Clamp(runnerHardCloseHourVn, 1, 24));
            TimeSpan start = TimeSpan.FromHours(Math.Clamp(startHourVn, 0, 23));
            return tod >= end || tod < start;
        }

        public static double GetEffectiveRiskPercent(double currentBalance, SndStrategyParams p)
        {
            if (p == null)
                return 0.25;
            if (!p.EnableProfitCushionScaling || p.StartingAccountBalance <= 0.0 || currentBalance <= p.StartingAccountBalance)
                return p.RiskPercent;

            double cushionPct = ((currentBalance - p.StartingAccountBalance) / p.StartingAccountBalance) * 100.0;
            return cushionPct >= p.ProfitCushionThresholdPercent ? p.CushionRiskPercent : p.RiskPercent;
        }

        #endregion

        #region Indicators & Closed-Bar Causality

        public static int ResolveLastClosedBarOffset(DateTime latestBarOpenTimeUtc, DateTime utcNow, TimeSpan primaryDuration)
        {
            var openUtc = latestBarOpenTimeUtc.Kind == DateTimeKind.Utc
                ? latestBarOpenTimeUtc
                : DateTime.SpecifyKind(latestBarOpenTimeUtc, DateTimeKind.Utc);
            var nowUtc = utcNow.Kind == DateTimeKind.Utc
                ? utcNow
                : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);

            if (primaryDuration > TimeSpan.Zero)
                return openUtc + primaryDuration <= nowUtc ? 0 : 1;

            return openUtc < nowUtc ? 0 : 1;
        }

        public static int FindLastClosedHtfIndex(TimeSeries openTimes, int count, DateTime currentBarCloseUtc, TimeSpan htfDuration)
        {
            if (openTimes == null || count <= 0)
                return -1;

            for (int i = count - 1; i >= 0; i--)
            {
                DateTime barOpen = openTimes[i].Kind == DateTimeKind.Utc
                    ? openTimes[i]
                    : DateTime.SpecifyKind(openTimes[i], DateTimeKind.Utc);

                if (i < count - 1)
                {
                    DateTime nextOpen = openTimes[i + 1].Kind == DateTimeKind.Utc
                        ? openTimes[i + 1]
                        : DateTime.SpecifyKind(openTimes[i + 1], DateTimeKind.Utc);
                    if (nextOpen <= currentBarCloseUtc)
                        return i;
                }

                if (htfDuration > TimeSpan.Zero && barOpen + htfDuration <= currentBarCloseUtc)
                    return i;
            }
            return -1;
        }

        public static double[] ComputeWilderAtr(IReadOnlyList<BarSnapshot> bars, int period)
        {
            if (bars == null)
                return Array.Empty<double>();

            double[] atr = new double[bars.Count];
            for (int i = 0; i < atr.Length; i++)
                atr[i] = double.NaN;

            if (bars.Count < period + 1 || period < 1)
                return atr;

            double sum = 0.0;
            for (int i = 0; i < period; i++)
            {
                double tr = i == 0
                    ? bars[0].High - bars[0].Low
                    : Math.Max(bars[i].High - bars[i].Low,
                        Math.Max(Math.Abs(bars[i].High - bars[i - 1].Close), Math.Abs(bars[i].Low - bars[i - 1].Close)));
                sum += tr;
            }

            double prevAtr = sum / period;
            atr[period - 1] = prevAtr;

            for (int i = period; i < bars.Count; i++)
            {
                double tr = Math.Max(bars[i].High - bars[i].Low,
                    Math.Max(Math.Abs(bars[i].High - bars[i - 1].Close), Math.Abs(bars[i].Low - bars[i - 1].Close)));
                prevAtr = ((prevAtr * (period - 1)) + tr) / period;
                atr[i] = prevAtr;
            }

            return atr;
        }

        public static double[] ComputeEma(IReadOnlyList<BarSnapshot> bars, int period)
        {
            if (bars == null)
                return Array.Empty<double>();

            double[] ema = new double[bars.Count];
            for (int i = 0; i < ema.Length; i++)
                ema[i] = double.NaN;

            if (bars.Count < period || period < 1)
                return ema;

            double sum = 0.0;
            for (int i = 0; i < period; i++)
                sum += bars[i].Close;

            double prev = sum / period;
            ema[period - 1] = prev;
            double mult = 2.0 / (period + 1);

            for (int i = period; i < bars.Count; i++)
            {
                prev = ((bars[i].Close - prev) * mult) + prev;
                ema[i] = prev;
            }

            return ema;
        }

        public static bool TryResolveTimeFrameDuration(TimeFrame tf, out TimeSpan duration)
        {
            duration = TimeSpan.Zero;
            if (tf == null) return false;
            if (tf == TimeFrame.Minute) { duration = TimeSpan.FromMinutes(1); return true; }
            if (tf == TimeFrame.Minute5) { duration = TimeSpan.FromMinutes(5); return true; }
            if (tf == TimeFrame.Minute15) { duration = TimeSpan.FromMinutes(15); return true; }
            if (tf == TimeFrame.Minute30) { duration = TimeSpan.FromMinutes(30); return true; }
            if (tf == TimeFrame.Hour) { duration = TimeSpan.FromHours(1); return true; }
            if (tf == TimeFrame.Hour4) { duration = TimeSpan.FromHours(4); return true; }
            if (tf == TimeFrame.Daily) { duration = TimeSpan.FromDays(1); return true; }
            if (tf == TimeFrame.Weekly) { duration = TimeSpan.FromDays(7); return true; }
            return false;
        }

        #endregion

        #region H1 Bias & Supply/Demand Zone Detection

        public static H1BiasResult EvaluateH1Bias(IReadOnlyList<BarSnapshot> closedH1Bars, SndStrategyParams p)
        {
            var res = new H1BiasResult
            {
                Direction = BiasDirection.Neutral,
                EmaValue = double.NaN,
                LastSwingHigh = double.NaN,
                LastSwingLow = double.NaN,
                Reason = "Insufficient H1 bars"
            };

            if (p == null || closedH1Bars == null || closedH1Bars.Count < Math.Max(p.H1EmaPeriod + 2, p.H1SwingLookback + 5))
                return res;

            double[] ema = ComputeEma(closedH1Bars, p.H1EmaPeriod);
            double[] fastEma = p.RequireH1DualEmaAlignment ? ComputeEma(closedH1Bars, Math.Max(2, p.H1FastEmaPeriod)) : null;
            double[] atr = ComputeWilderAtr(closedH1Bars, p.AtrPeriod);
            int lastIdx = closedH1Bars.Count - 1;
            double curEma = ema[lastIdx];
            double curClose = closedH1Bars[lastIdx].Close;
            if (!double.IsFinite(curEma))
                return res;

            res.EmaValue = curEma;

            if (p.RequireH1DualEmaAlignment && fastEma != null)
            {
                double curFast = fastEma[lastIdx];
                if (!double.IsFinite(curFast))
                    return res;

                if (curClose > curFast && curFast > curEma)
                {
                    res.Direction = BiasDirection.Bullish;
                    res.Reason = "H1 Dual EMA Bullish";
                }
                else if (curClose < curFast && curFast < curEma)
                {
                    res.Direction = BiasDirection.Bearish;
                    res.Reason = "H1 Dual EMA Bearish";
                }
                else
                {
                    res.Direction = BiasDirection.Neutral;
                    res.Reason = "H1 Dual EMA Mixed";
                }

                if (p.AllowH1ExtremeCounterTrend)
                    res.ExtremeZones = DetectZonesForSeries(closedH1Bars, atr, ZoneTier.H1Extreme, 72, null, p);
                return res;
            }

            // Detect last two swing highs and swing lows (2-bar fractal)
            var swingHighs = new List<double>();
            var swingLows = new List<double>();
            int scanStart = Math.Max(2, closedH1Bars.Count - Math.Max(20, p.H1SwingLookback * 3));
            for (int i = scanStart; i <= lastIdx - 2; i++)
            {
                double h = closedH1Bars[i].High;
                if (h > closedH1Bars[i - 1].High && h > closedH1Bars[i - 2].High &&
                    h >= closedH1Bars[i + 1].High && h >= closedH1Bars[i + 2].High)
                {
                    swingHighs.Add(h);
                }

                double l = closedH1Bars[i].Low;
                if (l < closedH1Bars[i - 1].Low && l < closedH1Bars[i - 2].Low &&
                    l <= closedH1Bars[i + 1].Low && l <= closedH1Bars[i + 2].Low)
                {
                    swingLows.Add(l);
                }
            }

            if (swingHighs.Count > 0) res.LastSwingHigh = swingHighs[swingHighs.Count - 1];
            if (swingLows.Count > 0) res.LastSwingLow = swingLows[swingLows.Count - 1];

            bool emaBull = curClose > curEma;
            bool emaBear = curClose < curEma;

            bool structBull = swingHighs.Count >= 2 && swingLows.Count >= 2 &&
                              swingHighs[swingHighs.Count - 1] > swingHighs[swingHighs.Count - 2] &&
                              swingLows[swingLows.Count - 1] > swingLows[swingLows.Count - 2];

            bool structBear = swingHighs.Count >= 2 && swingLows.Count >= 2 &&
                              swingHighs[swingHighs.Count - 1] < swingHighs[swingHighs.Count - 2] &&
                              swingLows[swingLows.Count - 1] < swingLows[swingLows.Count - 2];

            if (emaBull && (structBull || (double.IsFinite(res.LastSwingLow) && curClose > res.LastSwingLow)))
            {
                res.Direction = BiasDirection.Bullish;
                res.Reason = structBull ? "H1 EMA50 + HH/HL" : "H1 > EMA50";
            }
            else if (emaBear && (structBear || (double.IsFinite(res.LastSwingHigh) && curClose < res.LastSwingHigh)))
            {
                res.Direction = BiasDirection.Bearish;
                res.Reason = structBear ? "H1 EMA50 + LH/LL" : "H1 < EMA50";
            }
            else
            {
                res.Direction = emaBull ? BiasDirection.Bullish : (emaBear ? BiasDirection.Bearish : BiasDirection.Neutral);
                res.Reason = "H1 EMA50 lean";
            }

            if (p.AllowH1ExtremeCounterTrend)
                res.ExtremeZones = DetectZonesForSeries(closedH1Bars, atr, ZoneTier.H1Extreme, 72, null, p);

            return res;
        }

        public static List<SndZone> BuildActiveZoneInventory(
            IReadOnlyList<BarSnapshot> closedM15Bars,
            IReadOnlyList<BarSnapshot> closedM5Bars,
            H1BiasResult h1Bias,
            HashSet<string> tradedZoneIds,
            SndStrategyParams p)
        {
            var result = new List<SndZone>();
            if (p == null)
                return result;

            if (p.EnableTier1M15Zones && closedM15Bars != null && closedM15Bars.Count > p.AtrPeriod + 10)
            {
                double[] m15Atr = ComputeWilderAtr(closedM15Bars, p.AtrPeriod);
                var m15Zones = DetectZonesForSeries(closedM15Bars, m15Atr, ZoneTier.M15Primary, p.MaxZoneAgeBarsM15, tradedZoneIds, p);
                result.AddRange(m15Zones);

                if (p.EnableBreakerFlipZones)
                {
                    var breakers = DetectBreakerFlipZones(closedM15Bars, m15Atr, p.MaxZoneAgeBarsM15, tradedZoneIds, p);
                    result.AddRange(breakers);
                }
            }

            if (p.EnableTier2M5Zones && closedM5Bars != null && closedM5Bars.Count > p.AtrPeriod + 10)
            {
                double[] m5Atr = ComputeWilderAtr(closedM5Bars, p.AtrPeriod);
                var m5Zones = DetectZonesForSeries(closedM5Bars, m5Atr, ZoneTier.M5Continuation, p.MaxZoneAgeBarsM5, tradedZoneIds, p);
                foreach (var z in m5Zones)
                {
                    if (!p.EnableH1BiasFilter || h1Bias == null ||
                        (z.IsDemand && h1Bias.Direction == BiasDirection.Bullish) ||
                        (!z.IsDemand && h1Bias.Direction == BiasDirection.Bearish))
                    {
                        result.Add(z);
                    }
                }
            }

            // Sort Tier 1 M15 first, then freshest & highest quality
            result.Sort((a, b) =>
            {
                int tierCmp = ((int)a.Tier).CompareTo((int)b.Tier);
                if (tierCmp != 0) return tierCmp;
                int freshCmp = a.IsMitigated.CompareTo(b.IsMitigated);
                if (freshCmp != 0) return freshCmp;
                return b.ConfirmedAtUtc.CompareTo(a.ConfirmedAtUtc);
            });

            return result;
        }

        public static List<SndZone> DetectZonesForSeries(
            IReadOnlyList<BarSnapshot> bars,
            double[] atr,
            ZoneTier tier,
            int maxAgeBars,
            HashSet<string> tradedZoneIds,
            SndStrategyParams p)
        {
            var active = new List<SndZone>();
            if (bars == null || atr == null || bars.Count < p.AtrPeriod + 6)
                return active;

            int lastIdx = bars.Count - 1;
            int minIdx = Math.Max(p.AtrPeriod + p.BosLookbackBars + 2, lastIdx - maxAgeBars);

            for (int depIdx = minIdx; depIdx <= lastIdx - 1; depIdx++)
            {
                double curAtr = atr[depIdx];
                if (!double.IsFinite(curAtr) || curAtr <= 0.0)
                    continue;

                BarSnapshot dep = bars[depIdx];
                if (dep.Range <= 0.0)
                    continue;

                bool isDemand = dep.IsBullish;
                double depBodyRatio = dep.Body / dep.Range;
                bool singleDep = dep.Body >= p.MinDepartureBodyAtr * curAtr && depBodyRatio >= p.MinDepartureBodyRatio;
                bool twoBarDep = false;

                if (!singleDep && p.AllowTwoBarDisplacement && depIdx + 1 <= lastIdx)
                {
                    BarSnapshot dep2 = bars[depIdx + 1];
                    if (dep2.IsBullish == isDemand && dep.Range > 0.0 && dep2.Range > 0.0)
                    {
                        double combinedBody = dep.Body + dep2.Body;
                        double netMove = isDemand ? (dep2.Close - dep.Open) : (dep.Open - dep2.Close);
                        if (combinedBody >= 1.50 * p.MinDepartureBodyAtr * curAtr &&
                            netMove >= 1.30 * p.MinDepartureBodyAtr * curAtr &&
                            (dep.Body / dep.Range) >= p.MinDepartureBodyRatio * 0.80 &&
                            (dep2.Body / dep2.Range) >= p.MinDepartureBodyRatio * 0.80)
                        {
                            twoBarDep = true;
                        }
                    }
                }

                if (!singleDep && !twoBarDep)
                    continue;

                // Scan 1..MaxBaseCandles immediately preceding departure
                int maxBase = Math.Clamp(p.MaxBaseCandles, 1, 6);
                int bestBaseStart = -1;
                double bestProximal = 0.0;
                double bestDistal = 0.0;

                for (int len = 1; len <= maxBase; len++)
                {
                    int bStart = depIdx - len;
                    int bEnd = depIdx - 1;
                    if (bStart < 1)
                        break;

                    bool allCompact = true;
                    double minLow = double.MaxValue;
                    double maxHigh = double.MinValue;
                    double maxBodyHigh = double.MinValue;
                    double minBodyLow = double.MaxValue;

                    for (int k = bStart; k <= bEnd; k++)
                    {
                        double kAtr = double.IsFinite(atr[k]) && atr[k] > 0.0 ? atr[k] : curAtr;
                        if (bars[k].Body > p.MaxBaseBodyAtr * kAtr)
                        {
                            allCompact = false;
                            break;
                        }
                        if (bars[k].Low < minLow) minLow = bars[k].Low;
                        if (bars[k].High > maxHigh) maxHigh = bars[k].High;
                        double bHi = Math.Max(bars[k].Open, bars[k].Close);
                        double bLo = Math.Min(bars[k].Open, bars[k].Close);
                        if (bHi > maxBodyHigh) maxBodyHigh = bHi;
                        if (bLo < minBodyLow) minBodyLow = bLo;
                    }

                    if (!allCompact)
                        break;

                    double proximal = isDemand ? maxBodyHigh : minBodyLow;
                    double distal = isDemand ? minLow : maxHigh;
                    double width = Math.Abs(proximal - distal);
                    if (width >= p.MinZoneWidthAtr * curAtr && width <= p.MaxZoneWidthAtr * curAtr)
                    {
                        bestBaseStart = bStart;
                        bestProximal = proximal;
                        bestDistal = distal;
                    }
                }

                if (bestBaseStart < 0)
                    continue;

                // Check 3-candle FVG across [depIdx - 1, depIdx, depIdx + 1] or [depIdx, depIdx + 1, depIdx + 2]
                bool hasFvg = false;
                if (depIdx + 1 <= lastIdx)
                {
                    BarSnapshot c1 = bars[depIdx - 1];
                    BarSnapshot c3 = bars[depIdx + 1];
                    hasFvg = isDemand ? c1.High < c3.Low : c1.Low > c3.High;
                }
                if (!hasFvg && twoBarDep && depIdx + 2 <= lastIdx)
                {
                    BarSnapshot c1 = bars[depIdx];
                    BarSnapshot c3 = bars[depIdx + 2];
                    hasFvg = isDemand ? c1.High < c3.Low : c1.Low > c3.High;
                }

                // Check Break of Structure (BOS) over BosLookbackBars prior to base
                bool hasBos = false;
                int bosEnd = bestBaseStart - 1;
                int bosStart = Math.Max(0, bosEnd - p.BosLookbackBars + 1);
                if (bosEnd >= bosStart)
                {
                    if (isDemand)
                    {
                        double priorHigh = double.MinValue;
                        for (int k = bosStart; k <= bosEnd; k++)
                            if (bars[k].High > priorHigh) priorHigh = bars[k].High;
                        double depFollowClose = depIdx + 1 <= lastIdx
                            ? Math.Max(dep.Close, bars[depIdx + 1].Close)
                            : dep.Close;
                        hasBos = depFollowClose > priorHigh;
                    }
                    else
                    {
                        double priorLow = double.MaxValue;
                        for (int k = bosStart; k <= bosEnd; k++)
                            if (bars[k].Low < priorLow) priorLow = bars[k].Low;
                        double depFollowClose = depIdx + 1 <= lastIdx
                            ? Math.Min(dep.Close, bars[depIdx + 1].Close)
                            : dep.Close;
                        hasBos = depFollowClose < priorLow;
                    }
                }

                if (p.RequireBothFvgAndBos)
                {
                    if (p.RequireFvg && !hasFvg) continue;
                    if (p.RequireBos && !hasBos) continue;
                }
                else if (p.RequireFvg || p.RequireBos)
                {
                    bool okFvg = p.RequireFvg && hasFvg;
                    bool okBos = p.RequireBos && hasBos;
                    if (!okFvg && !okBos) continue;
                }

                int confirmedIdx = Math.Min(lastIdx, depIdx + 1);
                string zoneId = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}_{1}_{2:yyyyMMddHHmm}",
                    tier == ZoneTier.M15Primary ? "M15" : (tier == ZoneTier.M5Continuation ? "M5" : "H1"),
                    isDemand ? "D" : "S",
                    bars[bestBaseStart].OpenTimeUtc);

                if (tradedZoneIds != null && tradedZoneIds.Contains(zoneId))
                    continue;

                // Simulate lifecycle from confirmedIdx + 1 .. lastIdx
                bool invalidated = false;
                int touches = 0;
                bool insideTouch = false;
                double zoneHeight = Math.Abs(bestProximal - bestDistal);

                for (int k = confirmedIdx + 1; k <= lastIdx; k++)
                {
                    BarSnapshot b = bars[k];
                    if (isDemand)
                    {
                        if (b.Close < bestDistal)
                        {
                            invalidated = true;
                            break;
                        }
                        if (b.Low <= bestProximal)
                            insideTouch = true;
                        else if (insideTouch && b.Close >= bestProximal + zoneHeight)
                        {
                            touches++;
                            insideTouch = false;
                        }
                    }
                    else
                    {
                        if (b.Close > bestDistal)
                        {
                            invalidated = true;
                            break;
                        }
                        if (b.High >= bestProximal)
                            insideTouch = true;
                        else if (insideTouch && b.Close <= bestProximal - zoneHeight)
                        {
                            touches++;
                            insideTouch = false;
                        }
                    }
                }

                if (invalidated || touches >= p.MaxZoneTouches)
                    continue;

                double quality = (dep.Body / curAtr) + (hasFvg ? 0.5 : 0.0) + (hasBos ? 0.5 : 0.0);
                var zone = new SndZone
                {
                    Id = zoneId,
                    Tier = tier,
                    IsDemand = isDemand,
                    Proximal = bestProximal,
                    Distal = bestDistal,
                    FormedAtUtc = bars[bestBaseStart].OpenTimeUtc,
                    ConfirmedAtUtc = bars[confirmedIdx].OpenTimeUtc,
                    ConfirmedBarIndex = confirmedIdx,
                    TouchCount = touches,
                    IsMitigated = touches > 0,
                    HasFvg = hasFvg,
                    HasBos = hasBos,
                    QualityScore = quality
                };

                // Same-side overlap suppression: keep freshest / higher quality
                bool merged = false;
                for (int i = 0; i < active.Count; i++)
                {
                    var ex = active[i];
                    if (ex.IsDemand != zone.IsDemand)
                        continue;
                    bool overlaps = zone.Low <= ex.High && zone.High >= ex.Low;
                    if (overlaps)
                    {
                        if (zone.ConfirmedAtUtc > ex.ConfirmedAtUtc)
                            active[i] = zone;
                        merged = true;
                        break;
                    }
                }
                if (!merged)
                    active.Add(zone);
            }

            return active;
        }

        #endregion

        #region M5 Confirmation Trigger Engine

        public static M5TriggerSignal EvaluateM5Trigger(
            IReadOnlyList<BarSnapshot> closedM5Bars,
            IReadOnlyList<SndZone> activeZones,
            H1BiasResult h1Bias,
            double m5Atr,
            double quoteEntryPlaceholder,
            double currentBid,
            double currentAsk,
            SndStrategyParams p)
        {
            if (p == null || closedM5Bars == null || closedM5Bars.Count < Math.Max(6, p.MicroChochLookbackBars + 2) ||
                activeZones == null || activeZones.Count == 0 || !double.IsFinite(m5Atr) || m5Atr <= 0.0)
            {
                return null;
            }

            int n = closedM5Bars.Count;
            BarSnapshot cur = closedM5Bars[n - 1];
            BarSnapshot prev = closedM5Bars[n - 2];
            double tol = p.ZoneTouchToleranceAtr * m5Atr;

            for (int i = 0; i < activeZones.Count; i++)
            {
                SndZone zone = activeZones[i];
                if (zone.IsMitigated)
                    continue;

                // Check H1 Bias alignment unless reacting inside an H1 extreme zone
                if (p.EnableH1BiasFilter && h1Bias != null && h1Bias.Direction != BiasDirection.Neutral)
                {
                    bool aligned = (zone.IsDemand && h1Bias.Direction == BiasDirection.Bullish) ||
                                   (!zone.IsDemand && h1Bias.Direction == BiasDirection.Bearish);
                    if (!aligned)
                    {
                        bool inH1Extreme = false;
                        if (p.AllowH1ExtremeCounterTrend && h1Bias.ExtremeZones != null)
                        {
                            for (int h = 0; h < h1Bias.ExtremeZones.Count; h++)
                            {
                                var hz = h1Bias.ExtremeZones[h];
                                if (hz.IsDemand == zone.IsDemand && zone.Low <= hz.High && zone.High >= hz.Low)
                                {
                                    inH1Extreme = true;
                                    break;
                                }
                            }
                        }
                        if (!inH1Extreme)
                            continue;
                    }
                }

                if (zone.IsDemand)
                {
                    // Must dip into/near Demand zone without closing below Distal
                    bool touched = cur.Low <= zone.Proximal + tol && cur.Close >= zone.Distal;
                    if (!touched)
                        continue;

                    M5TriggerKind kind = DetectBullishM5Trigger(closedM5Bars, cur, prev, p);
                    if (kind == M5TriggerKind.None)
                        continue;

                    double entry = double.IsFinite(currentAsk) && currentAsk > 0.0 ? currentAsk : cur.Close;
                    double maxEntry = zone.Distal + (Math.Max(1.0, p.MaxEntryDistanceZoneMult) * Math.Max(zone.Height, m5Atr));
                    if (entry > maxEntry)
                        continue;

                    double rawSl = Math.Min(zone.Distal, cur.Low) - (p.SlBufferAtr * m5Atr);
                    double slDist = entry - rawSl;
                    if (slDist <= 0.0)
                        continue;

                    return new M5TriggerSignal
                    {
                        TriggerKind = kind,
                        ZoneTier = zone.Tier,
                        ZoneId = zone.Id,
                        Direction = TradeType.Buy,
                        EntryPrice = entry,
                        RawStopLossPrice = rawSl,
                        TakeProfitPrice = entry + (p.TargetRR * slDist),
                        ZoneProximal = zone.Proximal,
                        ZoneDistal = zone.Distal,
                        Reason = $"{zone.Tier} Demand {kind}"
                    };
                }
                else
                {
                    // Must spike into/near Supply zone without closing above Distal
                    bool touched = cur.High >= zone.Proximal - tol && cur.Close <= zone.Distal;
                    if (!touched)
                        continue;

                    M5TriggerKind kind = DetectBearishM5Trigger(closedM5Bars, cur, prev, p);
                    if (kind == M5TriggerKind.None)
                        continue;

                    double entry = double.IsFinite(currentBid) && currentBid > 0.0 ? currentBid : cur.Close;
                    double minEntry = zone.Distal - (Math.Max(1.0, p.MaxEntryDistanceZoneMult) * Math.Max(zone.Height, m5Atr));
                    if (entry < minEntry)
                        continue;

                    double rawSl = Math.Max(zone.Distal, cur.High) + (p.SlBufferAtr * m5Atr);
                    double slDist = rawSl - entry;
                    if (slDist <= 0.0)
                        continue;

                    return new M5TriggerSignal
                    {
                        TriggerKind = kind,
                        ZoneTier = zone.Tier,
                        ZoneId = zone.Id,
                        Direction = TradeType.Sell,
                        EntryPrice = entry,
                        RawStopLossPrice = rawSl,
                        TakeProfitPrice = entry - (p.TargetRR * slDist),
                        ZoneProximal = zone.Proximal,
                        ZoneDistal = zone.Distal,
                        Reason = $"{zone.Tier} Supply {kind}"
                    };
                }
            }

            return null;
        }

        private static M5TriggerKind DetectBullishM5Trigger(
            IReadOnlyList<BarSnapshot> bars,
            BarSnapshot cur,
            BarSnapshot prev,
            SndStrategyParams p)
        {
            if (cur.Range <= 0.0 || !cur.IsBullish)
                return M5TriggerKind.None;

            double bodyRatio = cur.Body / cur.Range;
            bool upperClose = cur.ClosePositionInRange >= (1.0 - p.MaxClosePositionInRange);

            if (p.EnableEngulfingTrigger &&
                bodyRatio >= p.MinTriggerBodyRatio &&
                upperClose &&
                (cur.Close > prev.High || (prev.IsBearish && cur.Close > prev.Open)))
            {
                return M5TriggerKind.Engulfing;
            }

            if (p.EnableRejectionTrigger &&
                (cur.LowerWick / cur.Range) >= p.MinRejectionWickRatio &&
                upperClose)
            {
                return M5TriggerKind.RejectionPin;
            }

            if (p.EnableMicroChochTrigger && bars.Count >= p.MicroChochLookbackBars + 2)
            {
                int start = bars.Count - 1 - p.MicroChochLookbackBars;
                double microHigh = double.MinValue;
                for (int k = start; k < bars.Count - 1; k++)
                {
                    if (bars[k].High > microHigh) microHigh = bars[k].High;
                }
                if (cur.Close > microHigh && bodyRatio >= p.MinTriggerBodyRatio * 0.8)
                    return M5TriggerKind.MicroChoch;
            }

            if (p.EnableFvgRetestTrigger && bodyRatio >= 0.35 && cur.ClosePositionInRange >= 0.55)
                return M5TriggerKind.FvgRetest;

            return M5TriggerKind.None;
        }

        private static M5TriggerKind DetectBearishM5Trigger(
            IReadOnlyList<BarSnapshot> bars,
            BarSnapshot cur,
            BarSnapshot prev,
            SndStrategyParams p)
        {
            if (cur.Range <= 0.0 || !cur.IsBearish)
                return M5TriggerKind.None;

            double bodyRatio = cur.Body / cur.Range;
            bool lowerClose = cur.ClosePositionInRange <= p.MaxClosePositionInRange;

            if (p.EnableEngulfingTrigger &&
                bodyRatio >= p.MinTriggerBodyRatio &&
                lowerClose &&
                (cur.Close < prev.Low || (prev.IsBullish && cur.Close < prev.Open)))
            {
                return M5TriggerKind.Engulfing;
            }

            if (p.EnableRejectionTrigger &&
                (cur.UpperWick / cur.Range) >= p.MinRejectionWickRatio &&
                lowerClose)
            {
                return M5TriggerKind.RejectionPin;
            }

            if (p.EnableMicroChochTrigger && bars.Count >= p.MicroChochLookbackBars + 2)
            {
                int start = bars.Count - 1 - p.MicroChochLookbackBars;
                double microLow = double.MaxValue;
                for (int k = start; k < bars.Count - 1; k++)
                {
                    if (bars[k].Low < microLow) microLow = bars[k].Low;
                }
                if (cur.Close < microLow && bodyRatio >= p.MinTriggerBodyRatio * 0.8)
                    return M5TriggerKind.MicroChoch;
            }

            if (p.EnableFvgRetestTrigger && bodyRatio >= 0.35 && cur.ClosePositionInRange <= 0.45)
                return M5TriggerKind.FvgRetest;

            return M5TriggerKind.None;
        }

        #endregion

        #region Sizing, Spread, Trailing & FTMO Daily Protection

        public static bool PassesSpreadGate(
            double ask,
            double bid,
            double atr,
            double maxSpreadAtr,
            double maxAbsoluteSpreadPrice,
            out double spread)
        {
            spread = ask - bid;
            if (!double.IsFinite(spread) || spread < 0.0)
                return false;
            if (maxAbsoluteSpreadPrice > 0.0 && spread > maxAbsoluteSpreadPrice)
                return false;
            if (maxSpreadAtr > 0.0 && atr > 0.0 && spread > maxSpreadAtr * atr)
                return false;
            return true;
        }

        public static OrderSizingResult CalculateOrderSizing(
            TradeType direction,
            double entryPrice,
            double rawStopLossPrice,
            double m5Atr,
            double minSlPrice,
            double maxSlAtr,
            double targetRR,
            double accountBalance,
            double riskPercent,
            double pipSize,
            double pipValue,
            double tickSize,
            double volumeMin,
            double volumeMax,
            double volumeStep,
            double freeMargin,
            Func<double, double> normalizeVolumeDown,
            Func<TradeType, double, double> getEstimatedMargin,
            ZoneTier tier,
            M5TriggerKind triggerKind,
            string zoneId)
        {
            var res = new OrderSizingResult { IsValid = false };

            if (!double.IsFinite(entryPrice) || !double.IsFinite(rawStopLossPrice) ||
                !double.IsFinite(m5Atr) || m5Atr <= 0.0 ||
                !double.IsFinite(accountBalance) || accountBalance <= 0.0 ||
                pipSize <= 0.0 || pipValue <= 0.0 || tickSize <= 0.0)
            {
                res.RejectionReason = "Invalid market/account inputs";
                return res;
            }

            double rawSlDist = direction == TradeType.Buy
                ? entryPrice - rawStopLossPrice
                : rawStopLossPrice - entryPrice;

            double minSl = Math.Max(tickSize * 5.0, minSlPrice);
            double maxSl = Math.Max(minSl, maxSlAtr * m5Atr);
            if (rawSlDist <= 0.0 || rawSlDist > maxSl)
            {
                res.RejectionReason = $"SL distance {rawSlDist:F2} outside (0, {maxSl:F2}]";
                return res;
            }

            double slDist = Math.Max(minSl, rawSlDist);
            double alignedSl = direction == TradeType.Buy
                ? Math.Round((entryPrice - slDist) / tickSize, MidpointRounding.AwayFromZero) * tickSize
                : Math.Round((entryPrice + slDist) / tickSize, MidpointRounding.AwayFromZero) * tickSize;

            slDist = Math.Abs(entryPrice - alignedSl);
            double tpDist = Math.Max(slDist * Math.Max(1.0, targetRR), tickSize * 5.0);
            double alignedTp = direction == TradeType.Buy
                ? Math.Round((entryPrice + tpDist) / tickSize, MidpointRounding.AwayFromZero) * tickSize
                : Math.Round((entryPrice - tpDist) / tickSize, MidpointRounding.AwayFromZero) * tickSize;

            double slPips = slDist / pipSize;
            double tpPips = Math.Abs(alignedTp - entryPrice) / pipSize;
            double riskMoney = accountBalance * (riskPercent / 100.0);

            if (riskMoney <= 0.0 || slPips <= 0.0)
            {
                res.RejectionReason = "Non-positive risk budget";
                return res;
            }

            double rawUnits = riskMoney / (slPips * pipValue);
            double normalized = normalizeVolumeDown != null
                ? normalizeVolumeDown(rawUnits)
                : FloorToStep(rawUnits, volumeStep);

            if (normalized > volumeMax)
                normalized = normalizeVolumeDown != null ? normalizeVolumeDown(volumeMax) : volumeMax;

            if (normalized < volumeMin)
            {
                res.RejectionReason = $"Computed volume {normalized:F2} below min {volumeMin:F2}";
                return res;
            }

            if (getEstimatedMargin != null && freeMargin > 0.0)
            {
                double estMargin = getEstimatedMargin(direction, normalized);
                double safeMargin = freeMargin * 0.85;
                if (estMargin > safeMargin && estMargin > 0.0)
                {
                    double scaled = normalized * (safeMargin / estMargin);
                    normalized = normalizeVolumeDown != null ? normalizeVolumeDown(scaled) : FloorToStep(scaled, volumeStep);
                    if (normalized < volumeMin)
                    {
                        res.RejectionReason = "Insufficient free margin for minimum volume";
                        return res;
                    }
                }
            }

            res.IsValid = true;
            res.VolumeInUnits = normalized;
            res.StopLossPrice = alignedSl;
            res.TakeProfitPrice = alignedTp;
            res.SlDistancePrice = slDist;
            res.SlPips = slPips;
            res.TpPips = tpPips;
            res.Comment = string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|R={3:F4}",
                tier,
                triggerKind,
                zoneId ?? string.Empty,
                slDist);
            return res;
        }

        public static DailyProtectionState EvaluateDailyProtectionState(
            double dayStartEquity,
            double dailyRealizedProfit,
            double dailyFloatingProfit,
            bool wasGreenDayArmed,
            SndStrategyParams p)
        {
            var state = new DailyProtectionState();
            if (p == null || dayStartEquity <= 0.0)
                return state;

            double realizedPct = (dailyRealizedProfit / dayStartEquity) * 100.0;
            double totalPct = ((dailyRealizedProfit + dailyFloatingProfit) / dayStartEquity) * 100.0;

            state.RealizedPnlPercent = realizedPct;
            state.TotalPnlPercent = totalPct;

            if (p.MaxDailyLossPercent > 0.0 && totalPct <= -p.MaxDailyLossPercent)
                state.IsLossHalted = true;

            if (p.DailyProfitTargetPercent > 0.0 && realizedPct >= p.DailyProfitTargetPercent)
                state.IsTargetLocked = true;

            if (p.DailyHardProfitCapPercent > 0.0 && totalPct >= p.DailyHardProfitCapPercent)
                state.IsHardCapHit = true;

            bool armed = wasGreenDayArmed || (p.EnableGreenDayProtection && realizedPct >= p.GreenDayTriggerPercent);
            state.IsGreenDayArmed = armed;

            if (p.EnableGreenDayProtection && armed && totalPct <= p.GreenDayFloorPercent)
                state.IsGreenDayFloorHit = true;

            return state;
        }

        public static bool TryComputeTrailingStop(
            TradeType direction,
            double entryPrice,
            double currentStopLoss,
            double initialRiskPrice,
            double peakFavorableR,
            double currentClosePrice,
            double currentMarketBid,
            double currentMarketAsk,
            IReadOnlyList<BarSnapshot> closedBars,
            double atr,
            double tickSize,
            SndStrategyParams p,
            out double newStopLossPrice)
        {
            newStopLossPrice = currentStopLoss;

            if (p == null || p.TrailingTriggerRR <= 0.0 || initialRiskPrice <= 0.0 ||
                !double.IsFinite(entryPrice) || !double.IsFinite(currentClosePrice) ||
                !double.IsFinite(currentMarketBid) || !double.IsFinite(currentMarketAsk))
            {
                return false;
            }

            double closeDiff = direction == TradeType.Buy ? currentClosePrice - entryPrice : entryPrice - currentClosePrice;
            double currentCloseR = closeDiff / initialRiskPrice;
            double effectivePeakR = Math.Max(peakFavorableR, currentCloseR);
            if (effectivePeakR < p.TrailingTriggerRR)
                return false;

            double tick = tickSize > 0.0 ? tickSize : 0.01;
            double beBuffer = Math.Max(0, p.BreakevenBufferTicks) * tick;
            double excessR = Math.Max(0.0, currentCloseR - p.TrailingTriggerRR);
            double lockOffset = Math.Max(beBuffer, excessR * 0.5 * initialRiskPrice);
            double candidate = direction == TradeType.Buy ? entryPrice + lockOffset : entryPrice - lockOffset;

            if (p.TrailingLookbackBars > 0 && closedBars != null && closedBars.Count > 0 && atr > 0.0)
            {
                int look = Math.Min(p.TrailingLookbackBars, closedBars.Count);
                int start = closedBars.Count - look;
                if (direction == TradeType.Buy)
                {
                    double swingLow = double.MaxValue;
                    for (int i = start; i < closedBars.Count; i++)
                        if (closedBars[i].Low < swingLow) swingLow = closedBars[i].Low;
                    double swingTrail = swingLow - (p.SlBufferAtr * atr);
                    if (swingTrail >= entryPrice + beBuffer)
                        candidate = Math.Max(swingTrail, candidate);
                }
                else
                {
                    double swingHigh = double.MinValue;
                    for (int i = start; i < closedBars.Count; i++)
                        if (closedBars[i].High > swingHigh) swingHigh = closedBars[i].High;
                    double swingTrail = swingHigh + (p.SlBufferAtr * atr);
                    if (swingTrail <= entryPrice - beBuffer)
                        candidate = Math.Min(swingTrail, candidate);
                }
            }

            candidate = Math.Round(candidate / tick, MidpointRounding.AwayFromZero) * tick;
            bool validSide = direction == TradeType.Buy
                ? candidate < currentMarketBid - tick
                : candidate > currentMarketAsk + tick;
            if (!validSide)
                return false;

            bool strictlyBetter = direction == TradeType.Buy
                ? (!double.IsFinite(currentStopLoss) || currentStopLoss <= 0.0 || candidate > currentStopLoss + (tick * 0.5))
                : (!double.IsFinite(currentStopLoss) || currentStopLoss <= 0.0 || candidate < currentStopLoss - (tick * 0.5));
            if (!strictlyBetter)
                return false;

            newStopLossPrice = candidate;
            return true;
        }

        public static List<SndZone> DetectBreakerFlipZones(
            IReadOnlyList<BarSnapshot> bars,
            double[] atr,
            int maxAgeBars,
            HashSet<string> tradedZoneIds,
            SndStrategyParams p)
        {
            var breakers = new List<SndZone>();
            if (bars == null || atr == null || bars.Count < p.AtrPeriod + 10)
                return breakers;

            int lastIdx = bars.Count - 1;
            int minIdx = Math.Max(p.AtrPeriod + p.BosLookbackBars + 2, lastIdx - maxAgeBars);

            for (int depIdx = minIdx; depIdx <= lastIdx - 3; depIdx++)
            {
                double curAtr = atr[depIdx];
                if (!double.IsFinite(curAtr) || curAtr <= 0.0)
                    continue;

                BarSnapshot dep = bars[depIdx];
                if (dep.Range <= 0.0)
                    continue;
                if (dep.Body < p.MinDepartureBodyAtr * curAtr || (dep.Body / dep.Range) < p.MinDepartureBodyRatio)
                    continue;

                bool origDemand = dep.IsBullish;
                int bIdx = depIdx - 1;
                if (bars[bIdx].Body > p.MaxBaseBodyAtr * curAtr)
                    continue;

                double origProximal = origDemand ? Math.Max(bars[bIdx].Open, bars[bIdx].Close) : Math.Min(bars[bIdx].Open, bars[bIdx].Close);
                double origDistal = origDemand ? bars[bIdx].Low : bars[bIdx].High;
                double width = Math.Abs(origProximal - origDistal);
                if (width < p.MinZoneWidthAtr * curAtr || width > p.MaxZoneWidthAtr * curAtr)
                    continue;

                // Look for impulsive break through origDistal to flip polarity
                int breakIdx = -1;
                for (int k = depIdx + 1; k <= Math.Min(lastIdx - 1, depIdx + 36); k++)
                {
                    double kAtr = double.IsFinite(atr[k]) && atr[k] > 0.0 ? atr[k] : curAtr;
                    BarSnapshot bk = bars[k];
                    bool broke = origDemand
                        ? (bk.IsBearish && bk.Close < origDistal && bk.Body >= 0.85 * p.MinDepartureBodyAtr * kAtr)
                        : (bk.IsBullish && bk.Close > origDistal && bk.Body >= 0.85 * p.MinDepartureBodyAtr * kAtr);
                    if (broke)
                    {
                        breakIdx = k;
                        break;
                    }
                }

                if (breakIdx < 0)
                    continue;

                bool flippedDemand = !origDemand;
                double flippedProximal = flippedDemand ? Math.Max(origProximal, origDistal) : Math.Min(origProximal, origDistal);
                double flippedDistal = flippedDemand ? Math.Min(origProximal, origDistal) : Math.Max(origProximal, origDistal);
                string zoneId = string.Format(CultureInfo.InvariantCulture, "BRK_{0}_{1:yyyyMMddHHmm}", flippedDemand ? "D" : "S", bars[breakIdx].OpenTimeUtc);

                if (tradedZoneIds != null && tradedZoneIds.Contains(zoneId))
                    continue;

                bool invalidated = false;
                int touches = 0;
                bool inside = false;
                for (int k = breakIdx + 1; k <= lastIdx; k++)
                {
                    BarSnapshot b = bars[k];
                    if (flippedDemand)
                    {
                        if (b.Close < flippedDistal) { invalidated = true; break; }
                        if (b.Low <= flippedProximal) inside = true;
                        else if (inside && b.Close >= flippedProximal + width) { touches++; inside = false; }
                    }
                    else
                    {
                        if (b.Close > flippedDistal) { invalidated = true; break; }
                        if (b.High >= flippedProximal) inside = true;
                        else if (inside && b.Close <= flippedProximal - width) { touches++; inside = false; }
                    }
                }

                if (invalidated || touches >= p.MaxZoneTouches)
                    continue;

                breakers.Add(new SndZone
                {
                    Id = zoneId,
                    Tier = ZoneTier.M15Breaker,
                    IsDemand = flippedDemand,
                    Proximal = flippedProximal,
                    Distal = flippedDistal,
                    FormedAtUtc = bars[bIdx].OpenTimeUtc,
                    ConfirmedAtUtc = bars[breakIdx].OpenTimeUtc,
                    ConfirmedBarIndex = breakIdx,
                    TouchCount = touches,
                    IsMitigated = touches > 0,
                    HasFvg = true,
                    HasBos = true,
                    QualityScore = 2.0
                });
            }

            return breakers;
        }

        public static M5TriggerSignal TryEvaluateBaseBreakout(
            IReadOnlyList<BarSnapshot> closedBars,
            H1BiasResult h1Bias,
            double atr,
            double currentBid,
            double currentAsk,
            SndStrategyParams p)
        {
            if (p == null || !p.EnableBaseBreakoutSetup || closedBars == null ||
                closedBars.Count < Math.Max(25, p.CompressionBars + 5) || !double.IsFinite(atr) || atr <= 0.0)
            {
                return null;
            }

            int n = closedBars.Count;
            int compBars = Math.Clamp(p.CompressionBars, 2, 6);
            BarSnapshot cur = closedBars[n - 1];
            if (cur.Range <= 0.0)
                return null;

            if (cur.Range < p.CompressionMinBreakoutAtr * atr || cur.Range > 2.50 * atr || (cur.Body / cur.Range) < 0.60)
                return null;

            double boxHigh = double.MinValue;
            double boxLow = double.MaxValue;
            for (int k = n - 1 - compBars; k < n - 1; k++)
            {
                if (closedBars[k].Range > p.CompressionMaxBarAtr * atr)
                    return null;
                if (closedBars[k].High > boxHigh) boxHigh = closedBars[k].High;
                if (closedBars[k].Low < boxLow) boxLow = closedBars[k].Low;
            }

            if ((boxHigh - boxLow) > p.MaxZoneWidthAtr * atr)
                return null;

            double[] ema20 = ComputeEma(closedBars, 20);
            double curEma = ema20[n - 1];
            if (!double.IsFinite(curEma))
                return null;

            if (cur.IsBullish && cur.Close > boxHigh && cur.Close > curEma)
            {
                if (p.EnableH1BiasFilter && h1Bias != null && h1Bias.Direction != BiasDirection.Bullish)
                    return null;

                double entry = double.IsFinite(currentAsk) && currentAsk > 0.0 ? currentAsk : cur.Close;
                double rawSl = boxLow - (p.SlBufferAtr * atr);
                double slDist = entry - rawSl;
                if (slDist <= 0.0) return null;

                return new M5TriggerSignal
                {
                    TriggerKind = M5TriggerKind.BaseBreakout,
                    ZoneTier = ZoneTier.M5Continuation,
                    ZoneId = string.Format(CultureInfo.InvariantCulture, "COMP_B_{0:yyyyMMddHHmm}", cur.OpenTimeUtc),
                    Direction = TradeType.Buy,
                    EntryPrice = entry,
                    RawStopLossPrice = rawSl,
                    TakeProfitPrice = entry + (p.TargetRR * slDist),
                    ZoneProximal = boxHigh,
                    ZoneDistal = boxLow,
                    Reason = "Base Compression Bull Breakout"
                };
            }

            if (cur.IsBearish && cur.Close < boxLow && cur.Close < curEma)
            {
                if (p.EnableH1BiasFilter && h1Bias != null && h1Bias.Direction != BiasDirection.Bearish)
                    return null;

                double entry = double.IsFinite(currentBid) && currentBid > 0.0 ? currentBid : cur.Close;
                double rawSl = boxHigh + (p.SlBufferAtr * atr);
                double slDist = rawSl - entry;
                if (slDist <= 0.0) return null;

                return new M5TriggerSignal
                {
                    TriggerKind = M5TriggerKind.BaseBreakout,
                    ZoneTier = ZoneTier.M5Continuation,
                    ZoneId = string.Format(CultureInfo.InvariantCulture, "COMP_S_{0:yyyyMMddHHmm}", cur.OpenTimeUtc),
                    Direction = TradeType.Sell,
                    EntryPrice = entry,
                    RawStopLossPrice = rawSl,
                    TakeProfitPrice = entry - (p.TargetRR * slDist),
                    ZoneProximal = boxLow,
                    ZoneDistal = boxHigh,
                    Reason = "Base Compression Bear Breakout"
                };
            }

            return null;
        }

        public static double FloorToStep(double value, double step)
        {
            if (step <= 0.0)
                return Math.Floor(value);
            return Math.Floor((value / step) + 1e-9) * step;
        }

        #endregion
    }
}
