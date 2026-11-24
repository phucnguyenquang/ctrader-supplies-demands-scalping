using System;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.Robots;

namespace cAlgo.Backtesting
{
    public sealed class BacktestConfig
    {
        public string PrimaryTimeFrame { get; set; } = "m5";
        public SndStrategyParams Params { get; set; } = new SndStrategyParams();

        public BacktestConfig Clone()
        {
            return new BacktestConfig
            {
                PrimaryTimeFrame = PrimaryTimeFrame,
                Params = Params != null ? Params.Clone() : new SndStrategyParams()
            };
        }
    }

    public sealed class SimulationCostModel
    {
        public double StartingBalance { get; set; } = 100_000.0;
        public double FixedSpreadPrice { get; set; } = 0.43;
        public double AdverseSlippagePrice { get; set; } = 0.0;
        /// <summary>FTMO XAUUSD default from manifest.json: $30 per $1M notional per side = 0.003%.</summary>
        public double CommissionPercentPerSide { get; set; } = 0.003;
        public double PipSize { get; set; } = 1.0;
        public double PipValue { get; set; } = 1.0;
        public double TickSize { get; set; } = 0.01;
        public int Digits { get; set; } = 2;
        public double VolumeMin { get; set; } = 1.0;
        public double VolumeMax { get; set; } = 10_000_000.0;
        public double VolumeStep { get; set; } = 1.0;
        public double Leverage { get; set; } = 30.0;

        public static SimulationCostModel FtmoDefault => new SimulationCostModel();

        public static SimulationCostModel FtmoStress => new SimulationCostModel
        {
            FixedSpreadPrice = 0.65,
            AdverseSlippagePrice = 0.25,
            CommissionPercentPerSide = 0.003,
            Leverage = 30.0
        };
    }

    public sealed class MarketDataSet
    {
        public BarSnapshot[] H1Bars { get; set; } = Array.Empty<BarSnapshot>();
        public BarSnapshot[] M15Bars { get; set; } = Array.Empty<BarSnapshot>();
        public BarSnapshot[] M5Bars { get; set; } = Array.Empty<BarSnapshot>();
        public BarSnapshot[] M1Bars { get; set; } = Array.Empty<BarSnapshot>();
    }

    public sealed class TradeRecord
    {
        public int PositionId { get; set; }
        public ZoneTier ZoneTier { get; set; }
        public M5TriggerKind TriggerKind { get; set; }
        public string ZoneId { get; set; }
        public TradeType Direction { get; set; }
        public DateTime EntryTimeUtc { get; set; }
        public DateTime CloseTimeUtc { get; set; }
        public double EntryPrice { get; set; }
        public double ExitPrice { get; set; }
        public double InitialStopLoss { get; set; }
        public double TakeProfitPrice { get; set; }
        public double InitialRiskPrice { get; set; }
        public double InitialVolume { get; set; }
        public double GrossProfit { get; set; }
        public double Commission { get; set; }
        public double NetProfit { get; set; }
        public double RealizedR { get; set; }
        public double MaxFavorableR { get; set; }
        public double MaxAdverseR { get; set; }
        public bool PartialTaken { get; set; }
        public bool BreakevenMoved { get; set; }
        public string ExitReason { get; set; }
        public int EntryVnHour { get; set; }
    }

    public sealed class FunnelCounters
    {
        public int SignalsGenerated { get; set; }
        public int SkipSpread { get; set; }
        public int SkipSizingOrMargin { get; set; }
        public int Executed { get; set; }
    }

    public sealed class BucketBreakdown
    {
        public string Key { get; set; }
        public int Trades { get; set; }
        public int Wins { get; set; }
        public double GrossProfit { get; set; }
        public double GrossLoss { get; set; }
        public double NetProfit { get; set; }
        public double NetR { get; set; }
    }

    public sealed class BacktestResult
    {
        public string Label { get; set; }
        public DateTime StartUtc { get; set; }
        public DateTime EndUtc { get; set; }
        public double StartingBalance { get; set; }
        public double EndingBalance { get; set; }
        public double EndingEquity { get; set; }
        public double NetProfit { get; set; }
        public double RoiPercent { get; set; }
        public double TotalCommissions { get; set; }
        public int TotalTrades { get; set; }
        public int WinningTrades { get; set; }
        public int LosingTrades { get; set; }
        public double WinRatePercent { get; set; }
        public double ProfitFactor { get; set; }
        public double TotalNetR { get; set; }
        public double ExpectancyR { get; set; }
        public int LongTrades { get; set; }
        public int ShortTrades { get; set; }
        public int MaxConsecutiveLosses { get; set; }
        public int KillSwitchTriggers { get; set; }
        public int TargetLockDays { get; set; }
        public int HardCapDays { get; set; }
        public int GreenFloorDays { get; set; }
        public int TradingDaysCount { get; set; }
        public double MaxDailyEquityDrawdownPercent { get; set; }
        public double MaxOverallLossFromStartPercent { get; set; }
        public double MaxPeakToTroughEquityDrawdownPercent { get; set; }
        public int Ftmo5PctDailyBreach { get; set; }
        public int Ftmo10PctOverallBreach { get; set; }
        public int FallbackBarCount { get; set; }
        public double Best30DayRoiPercent { get; set; }
        public double Avg30DayRoiPercent { get; set; }
        public int Step1PassWindows { get; set; }
        public int Step2PassWindows { get; set; }
        public int TotalRollingWindows { get; set; }
        public FunnelCounters Funnel { get; set; } = new FunnelCounters();
        public List<TradeRecord> Trades { get; set; } = new List<TradeRecord>();
        public List<BucketBreakdown> ByTier { get; set; } = new List<BucketBreakdown>();
        public List<BucketBreakdown> ByTrigger { get; set; } = new List<BucketBreakdown>();
        public List<BucketBreakdown> ByVnHour { get; set; } = new List<BucketBreakdown>();
        public List<BucketBreakdown> ByMonth { get; set; } = new List<BucketBreakdown>();
    }
}
