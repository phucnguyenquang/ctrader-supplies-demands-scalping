using System.Globalization;
using System.Text;

namespace cAlgo.Backtesting
{
    public static class ReportFormatter
    {
        public static string FormatSummary(BacktestResult r)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== {r.Label} ({r.StartUtc:yyyy-MM-dd} .. {r.EndUtc:yyyy-MM-dd}) ===");
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  Net Profit: {0:+$#,##0.00;-$#,##0.00;$0.00} ({1:+0.00;-0.00;0.00}%) | End Equity: ${2:#,##0.00} | Comm: -${3:F2}",
                r.NetProfit, r.RoiPercent, r.EndingEquity, r.TotalCommissions));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  Trades: {0} ({1}W / {2}L, WR {3:F1}%) | PF: {4:F2} | NetR: {5:+0.00;-0.00;0.00}R ({6:+0.000;-0.000;0.000}R/trade)",
                r.TotalTrades, r.WinningTrades, r.LosingTrades, r.WinRatePercent, r.ProfitFactor, r.TotalNetR, r.ExpectancyR));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  Direction: Long={0} | Short={1} | MaxConsecLoss={2} | ActiveDays={3} | Locks=(PDLL={4}, Target={5}, HardCap={6}, GreenFloor={7})",
                r.LongTrades, r.ShortTrades, r.MaxConsecutiveLosses, r.TradingDaysCount,
                r.KillSwitchTriggers, r.TargetLockDays, r.HardCapDays, r.GreenFloorDays));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  FTMO DD: MaxDaily={0:F2}% | MaxOverallStart={1:F2}% | PeakToTrough={2:F2}% | Breaches=(Daily5%={3}, Overall10%={4}) | FallbackBars={5}",
                r.MaxDailyEquityDrawdownPercent, r.MaxOverallLossFromStartPercent, r.MaxPeakToTroughEquityDrawdownPercent,
                r.Ftmo5PctDailyBreach, r.Ftmo10PctOverallBreach, r.FallbackBarCount));
            if (r.TotalRollingWindows > 0)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "  30-Day Rolling: Best={0:+0.00;-0.00;0.00}% | Avg={1:+0.00;-0.00;0.00}% | Step1(+10%)={2}/{4} | Step2(+5%)={3}/{4}",
                    r.Best30DayRoiPercent, r.Avg30DayRoiPercent, r.Step1PassWindows, r.Step2PassWindows, r.TotalRollingWindows));
            }
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "  Funnel: Signals={0} -> SkipSpread={1}, SkipSizing={2} -> Executed={3}",
                r.Funnel.SignalsGenerated, r.Funnel.SkipSpread, r.Funnel.SkipSizingOrMargin, r.Funnel.Executed));
            return sb.ToString();
        }

        public static string FormatBreakdowns(BacktestResult r)
        {
            var sb = new StringBuilder();
            AppendBuckets(sb, "By ZoneTier", r.ByTier);
            AppendBuckets(sb, "By TriggerKind", r.ByTrigger);
            AppendBuckets(sb, "By VN Hour (UTC+7)", r.ByVnHour);
            AppendBuckets(sb, "By Month", r.ByMonth);
            return sb.ToString();
        }

        private static void AppendBuckets(StringBuilder sb, string title, System.Collections.Generic.List<BucketBreakdown> list)
        {
            sb.AppendLine($"  -- {title} --");
            foreach (var b in list)
            {
                double wr = b.Trades > 0 ? (b.Wins * 100.0) / b.Trades : 0.0;
                double pf = b.GrossLoss > 0.0 ? b.GrossProfit / b.GrossLoss : (b.GrossProfit > 0.0 ? 99.99 : 0.0);
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "    {0,-18} | Trades={1,3} | WR={2,5:F1}% | PF={3,5:F2} | NetR={4,7:+0.00;-0.00;0.00}R | Net={5,10:+$#,##0.00;-$#,##0.00;$0.00}",
                    b.Key, b.Trades, wr, pf, b.NetR, b.NetProfit));
            }
        }
    }
}
