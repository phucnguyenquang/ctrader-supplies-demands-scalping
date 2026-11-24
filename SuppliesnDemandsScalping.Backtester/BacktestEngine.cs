using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using cAlgo.API;
using cAlgo.Robots;

namespace cAlgo.Backtesting
{
    public static class BacktestEngine
    {
        private sealed class SimPosition
        {
            public int PositionId { get; set; }
            public ZoneTier ZoneTier { get; set; }
            public M5TriggerKind TriggerKind { get; set; }
            public string ZoneId { get; set; }
            public TradeType Direction { get; set; }
            public DateTime EntryTimeUtc { get; set; }
            public double EntryPrice { get; set; }
            public double InitialStopLoss { get; set; }
            public double CurrentStopLoss { get; set; }
            public double TakeProfitPrice { get; set; }
            public double InitialRiskPrice { get; set; }
            public double InitialVolume { get; set; }
            public double RemainingVolume { get; set; }
            public double EntryCommissionTotal { get; set; }
            public double EntryCommissionRemaining { get; set; }
            public double TotalCommissionPaid { get; set; }
            public double RealizedPartialGross { get; set; }
            public bool PartialTaken { get; set; }
            public bool PartialUnsplittable { get; set; }
            public bool BreakevenMoved { get; set; }
            public double MaxFavorableR { get; set; }
            public double MaxAdverseR { get; set; }
            public int EntryVnHour { get; set; }
        }

        public static BacktestResult Run(
            MarketDataSet data,
            BacktestConfig config,
            DateTime startUtc,
            DateTime endUtc,
            SimulationCostModel costModel = null,
            string label = "Run")
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (config == null) throw new ArgumentNullException(nameof(config));

            var p = config.Params ?? new SndStrategyParams();
            var costs = costModel ?? SimulationCostModel.FtmoDefault;
            DateTime simStart = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
            DateTime simEnd = DateTime.SpecifyKind(endUtc, DateTimeKind.Utc);

            BarSnapshot[] m5Bars = data.M5Bars ?? Array.Empty<BarSnapshot>();
            BarSnapshot[] m15Bars = data.M15Bars ?? Array.Empty<BarSnapshot>();
            BarSnapshot[] h1Bars = data.H1Bars ?? Array.Empty<BarSnapshot>();
            BarSnapshot[] m1Bars = data.M1Bars ?? Array.Empty<BarSnapshot>();

            TimeSpan m5Dur = TimeSpan.FromMinutes(5);
            TimeSpan m15Dur = TimeSpan.FromMinutes(15);
            TimeSpan h1Dur = TimeSpan.FromHours(1);
            TimeSpan m1Dur = TimeSpan.FromMinutes(1);

            double[] m5Atr = SndScalpingStrategyCore.ComputeWilderAtr(m5Bars, p.AtrPeriod);

            var trades = new List<TradeRecord>();
            var funnel = new FunnelCounters();

            double balance = costs.StartingBalance;
            double peakEquity = costs.StartingBalance;
            double maxOverallLossFromStartPct = 0.0;
            double maxPeakToTroughPct = 0.0;
            double maxDailyDdPct = 0.0;

            var initDay = SndScalpingStrategyCore.GetVietnamTradingDayBoundsUtc(simStart);
            DateTime curTradingDateVn = initDay.TradingDateVn;
            double dayStartEquity = balance;
            double dailyRealizedProfit = 0.0;
            int tradesToday = 0;
            int consecLosses = 0;
            int barsSinceLastTrade = 9999;
            int maxConsecLossesObserved = 0;
            int killSwitchTriggers = 0;
            int targetLockDays = 0;
            int hardCapDays = 0;
            int greenFloorDays = 0;

            var protection = new DailyProtectionState();
            var tradedZoneIds = new HashSet<string>(StringComparer.Ordinal);
            var activeTradingDays = new HashSet<DateTime>();
            int nextPosId = 1;
            var openPositions = new List<SimPosition>();
            int fallbackBars = 0;

            double lastBid = m5Bars.Length > 0 ? m5Bars[0].Close : 0.0;
            double lastAsk = lastBid + costs.FixedSpreadPrice;

            int minM5Ready = Math.Max(p.AtrPeriod + 15, 40);
            int firstSimBar = Array.FindIndex(m5Bars, b => b.OpenTimeUtc >= simStart);
            if (firstSimBar < 0) firstSimBar = m5Bars.Length;

            int m1Cursor = 0;
            while (m1Cursor < m1Bars.Length && m1Bars[m1Cursor].OpenTimeUtc < simStart)
                m1Cursor++;

            int m15Cursor = -1;
            int h1Cursor = -1;
            int cachedH1Cursor = -2;
            H1BiasResult cachedH1Bias = new H1BiasResult { Direction = BiasDirection.Neutral };

            double ComputeFloatingProfit()
            {
                double floating = 0.0;
                for (int i = 0; i < openPositions.Count; i++)
                {
                    var pos = openPositions[i];
                    double exitPx = pos.Direction == TradeType.Buy ? lastBid : lastAsk;
                    double gross = ComputeGrossProfit(pos.Direction, pos.EntryPrice, exitPx, pos.RemainingVolume, costs);
                    floating += gross - pos.EntryCommissionRemaining;
                }
                return floating;
            }

            double ComputeEquity()
            {
                return balance + ComputeFloatingProfit();
            }

            void EvaluateStatsAndProtection()
            {
                double floating = ComputeFloatingProfit();
                double eq = balance + floating;
                if (eq > peakEquity) peakEquity = eq;

                if (dayStartEquity > 0.0)
                {
                    double dailyDd = ((dayStartEquity - eq) / dayStartEquity) * 100.0;
                    if (dailyDd > maxDailyDdPct) maxDailyDdPct = dailyDd;

                    var next = SndScalpingStrategyCore.EvaluateDailyProtectionState(
                        dayStartEquity,
                        dailyRealizedProfit,
                        floating,
                        protection.IsGreenDayArmed,
                        p);

                    if (next.IsLossHalted && !protection.IsLossHalted) killSwitchTriggers++;
                    if (next.IsTargetLocked && !protection.IsTargetLocked) targetLockDays++;
                    if (next.IsHardCapHit && !protection.IsHardCapHit) hardCapDays++;
                    if (next.IsGreenDayFloorHit && !protection.IsGreenDayFloorHit) greenFloorDays++;

                    protection = next;
                }

                if (costs.StartingBalance > 0.0)
                {
                    double overallDd = ((costs.StartingBalance - eq) / costs.StartingBalance) * 100.0;
                    if (overallDd > maxOverallLossFromStartPct) maxOverallLossFromStartPct = overallDd;
                }

                if (peakEquity > 0.0)
                {
                    double ptt = ((peakEquity - eq) / peakEquity) * 100.0;
                    if (ptt > maxPeakToTroughPct) maxPeakToTroughPct = ptt;
                }
            }

            void CheckDayRollover(DateTime utcNow)
            {
                var b = SndScalpingStrategyCore.GetVietnamTradingDayBoundsUtc(utcNow);
                if (b.TradingDateVn <= curTradingDateVn)
                    return;

                curTradingDateVn = b.TradingDateVn;
                dayStartEquity = ComputeEquity();
                dailyRealizedProfit = 0.0;
                tradesToday = 0;
                consecLosses = 0;
                protection = new DailyProtectionState();
            }

            void CloseSimPosition(SimPosition pos, DateTime closeUtc, double fillPrice, string reason)
            {
                double grossRem = ComputeGrossProfit(pos.Direction, pos.EntryPrice, fillPrice, pos.RemainingVolume, costs);
                double exitComm = ComputeCommission(fillPrice, pos.RemainingVolume, costs);

                balance += grossRem - exitComm;
                double totalGross = pos.RealizedPartialGross + grossRem;
                double totalComm = pos.TotalCommissionPaid + exitComm;
                double totalNet = totalGross - totalComm;
                dailyRealizedProfit += grossRem - exitComm;

                double denom = pos.InitialRiskPrice * pos.InitialVolume * (costs.PipValue / costs.PipSize);
                double realizedR = denom > 0.0 ? totalNet / denom : 0.0;

                if (totalNet < 0.0 && !pos.PartialTaken && !pos.BreakevenMoved)
                {
                    consecLosses++;
                    if (consecLosses > maxConsecLossesObserved)
                        maxConsecLossesObserved = consecLosses;
                }
                else if (totalNet > 0.0 || pos.PartialTaken || pos.BreakevenMoved)
                {
                    consecLosses = 0;
                }

                trades.Add(new TradeRecord
                {
                    PositionId = pos.PositionId,
                    ZoneTier = pos.ZoneTier,
                    TriggerKind = pos.TriggerKind,
                    ZoneId = pos.ZoneId,
                    Direction = pos.Direction,
                    EntryTimeUtc = pos.EntryTimeUtc,
                    CloseTimeUtc = closeUtc,
                    EntryPrice = pos.EntryPrice,
                    ExitPrice = fillPrice,
                    InitialStopLoss = pos.InitialStopLoss,
                    TakeProfitPrice = pos.TakeProfitPrice,
                    InitialRiskPrice = pos.InitialRiskPrice,
                    InitialVolume = pos.InitialVolume,
                    GrossProfit = totalGross,
                    Commission = totalComm,
                    NetProfit = totalNet,
                    RealizedR = realizedR,
                    MaxFavorableR = pos.MaxFavorableR,
                    MaxAdverseR = pos.MaxAdverseR,
                    PartialTaken = pos.PartialTaken,
                    BreakevenMoved = pos.BreakevenMoved,
                    ExitReason = reason,
                    EntryVnHour = SndScalpingStrategyCore.GetVietnamTime(pos.EntryTimeUtc).Hour
                });

                openPositions.Remove(pos);
            }

            void CloseAllOpen(DateTime closeUtc, string reason)
            {
                for (int i = openPositions.Count - 1; i >= 0; i--)
                {
                    var pos = openPositions[i];
                    double px = pos.Direction == TradeType.Buy
                        ? lastBid - costs.AdverseSlippagePrice
                        : lastAsk + costs.AdverseSlippagePrice;
                    CloseSimPosition(pos, closeUtc, px, reason);
                }
            }

            void ProcessIntrabar(BarSnapshot b, DateTime endTimeUtc)
            {
                lastBid = b.Close;
                lastAsk = lastBid + costs.FixedSpreadPrice;

                if (openPositions.Count == 0)
                    return;

                for (int idx = openPositions.Count - 1; idx >= 0; idx--)
                {
                    var pos = openPositions[idx];
                    bool isBuy = pos.Direction == TradeType.Buy;
                    double adverseBid = b.Low;
                    double favorableBid = b.High;
                    double adverseAsk = b.High + costs.FixedSpreadPrice;
                    double favorableAsk = b.Low + costs.FixedSpreadPrice;

                    if (pos.InitialRiskPrice > 0.0)
                    {
                        double favDist = isBuy ? favorableBid - pos.EntryPrice : pos.EntryPrice - favorableAsk;
                        double advDist = isBuy ? pos.EntryPrice - adverseBid : adverseAsk - pos.EntryPrice;
                        pos.MaxFavorableR = Math.Max(pos.MaxFavorableR, favDist / pos.InitialRiskPrice);
                        pos.MaxAdverseR = Math.Max(pos.MaxAdverseR, advDist / pos.InitialRiskPrice);
                    }

                    // 1. SL-first check (before KillSwitch / Equity checks)
                    bool slHit = isBuy ? adverseBid <= pos.CurrentStopLoss : adverseAsk >= pos.CurrentStopLoss;
                    if (slHit)
                    {
                        double slFill = isBuy
                            ? pos.CurrentStopLoss - costs.AdverseSlippagePrice
                            : pos.CurrentStopLoss + costs.AdverseSlippagePrice;
                        CloseSimPosition(pos, endTimeUtc, slFill, pos.BreakevenMoved ? "BREAKEVEN_SL" : "STOP_LOSS");
                        continue;
                    }

                    // 2. Partial Close at PartialCloseRR
                    if (p.PartialClosePercent > 0.0 && !pos.PartialTaken && !pos.PartialUnsplittable && pos.InitialRiskPrice > 0.0)
                    {
                        double pPrice = isBuy
                            ? pos.EntryPrice + (p.PartialCloseRR * pos.InitialRiskPrice)
                            : pos.EntryPrice - (p.PartialCloseRR * pos.InitialRiskPrice);
                        bool pHit = isBuy ? favorableBid >= pPrice : favorableAsk <= pPrice;
                        if (pHit)
                        {
                            double closeVol = SndScalpingStrategyCore.FloorToStep(pos.RemainingVolume * (p.PartialClosePercent / 100.0), costs.VolumeStep);
                            double remVol = pos.RemainingVolume - closeVol;
                            if (closeVol < costs.VolumeMin || remVol < costs.VolumeMin)
                            {
                                pos.PartialUnsplittable = true;
                            }
                            else
                            {
                                double fillP = isBuy ? pPrice - costs.AdverseSlippagePrice : pPrice + costs.AdverseSlippagePrice;
                                double pGross = ComputeGrossProfit(pos.Direction, pos.EntryPrice, fillP, closeVol, costs);
                                double pExitComm = ComputeCommission(fillP, closeVol, costs);
                                double pEntryCommShare = pos.EntryCommissionTotal * (closeVol / pos.InitialVolume);

                                balance += pGross - pExitComm;
                                dailyRealizedProfit += pGross - pExitComm;
                                pos.RealizedPartialGross += pGross;
                                pos.EntryCommissionRemaining -= pEntryCommShare;
                                pos.TotalCommissionPaid += pExitComm;
                                pos.RemainingVolume = remVol;
                                pos.PartialTaken = true;
                            }
                        }
                    }

                    // 3. Breakeven at BreakevenTriggerRR
                    if (p.BreakevenTriggerRR > 0.0 && !pos.BreakevenMoved && pos.InitialRiskPrice > 0.0)
                    {
                        double trigDist = p.BreakevenTriggerRR * pos.InitialRiskPrice;
                        double favDist = isBuy ? favorableBid - pos.EntryPrice : pos.EntryPrice - favorableAsk;
                        if (favDist >= trigDist)
                        {
                            double beRaw = isBuy
                                ? pos.EntryPrice + (p.BreakevenBufferTicks * costs.TickSize)
                                : pos.EntryPrice - (p.BreakevenBufferTicks * costs.TickSize);
                            double bePx = Math.Round(beRaw / costs.TickSize, MidpointRounding.AwayFromZero) * costs.TickSize;
                            bool better = isBuy ? bePx > pos.CurrentStopLoss : bePx < pos.CurrentStopLoss;
                            if (better)
                            {
                                pos.CurrentStopLoss = bePx;
                                pos.BreakevenMoved = true;
                            }
                        }
                    }

                    // 4. Take Profit
                    bool tpHit = isBuy ? favorableBid >= pos.TakeProfitPrice : favorableAsk <= pos.TakeProfitPrice;
                    if (tpHit)
                    {
                        double tpFill = isBuy
                            ? pos.TakeProfitPrice - costs.AdverseSlippagePrice
                            : pos.TakeProfitPrice + costs.AdverseSlippagePrice;
                        CloseSimPosition(pos, endTimeUtc, tpFill, "TAKE_PROFIT");
                    }
                }
            }

            void EnforceHardFlattens(DateTime utcNow)
            {
                if (openPositions.Count == 0)
                    return;

                if (protection.IsLossHalted)
                    CloseAllOpen(utcNow, "DAILY_PDLL_KILL_SWITCH");
                else if (protection.IsHardCapHit)
                    CloseAllOpen(utcNow, "DAILY_HARD_PROFIT_CAP");
                else if (protection.IsGreenDayFloorHit)
                    CloseAllOpen(utcNow, "GREEN_DAY_FLOOR_LOCK");
                else if (p.HardCloseAtSessionEnd)
                {
                    if (!p.EnableSmartSessionEndRunner)
                    {
                        if (SndScalpingStrategyCore.IsSessionHardCloseTimeUtc(utcNow, p.SessionStartHourVn, p.SessionEndHourVn))
                            CloseAllOpen(utcNow, "VN_1900_SESSION_CLOSE");
                    }
                    else
                    {
                        if (SndScalpingStrategyCore.IsSmartRunnerHardCloseTimeUtc(utcNow, p.SessionStartHourVn, p.RunnerHardCloseHourVn))
                        {
                            CloseAllOpen(utcNow, "VN_RUNNER_HARD_CLOSE");
                            return;
                        }
                        if (SndScalpingStrategyCore.IsSessionHardCloseTimeUtc(utcNow, p.SessionStartHourVn, p.SessionEndHourVn))
                        {
                            for (int k = openPositions.Count - 1; k >= 0; k--)
                            {
                                var pos = openPositions[k];
                                double px = pos.Direction == TradeType.Buy ? lastBid : lastAsk;
                                double diff = pos.Direction == TradeType.Buy ? px - pos.EntryPrice : pos.EntryPrice - px;
                                double curR = pos.InitialRiskPrice > 0.0 ? diff / pos.InitialRiskPrice : 0.0;
                                if (curR < p.SmartRunnerMinProfitR)
                                {
                                    double closePx = pos.Direction == TradeType.Buy ? lastBid - costs.AdverseSlippagePrice : lastAsk + costs.AdverseSlippagePrice;
                                    CloseSimPosition(pos, utcNow, closePx, "SMART_CLOSE");
                                }
                                else
                                {
                                    double lockPx = pos.Direction == TradeType.Buy
                                        ? pos.EntryPrice + (p.SmartRunnerLockR * pos.InitialRiskPrice)
                                        : pos.EntryPrice - (p.SmartRunnerLockR * pos.InitialRiskPrice);
                                    lockPx = Math.Round(lockPx / costs.TickSize, MidpointRounding.AwayFromZero) * costs.TickSize;
                                    bool better = pos.Direction == TradeType.Buy ? lockPx > pos.CurrentStopLoss : lockPx < pos.CurrentStopLoss;
                                    if (better)
                                    {
                                        pos.CurrentStopLoss = lockPx;
                                        pos.BreakevenMoved = true;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            var m5Slice = new List<BarSnapshot>(256);
            var m15Slice = new List<BarSnapshot>(260);
            var h1Slice = new List<BarSnapshot>(140);
            var trailSlice = new List<BarSnapshot>(24);

            for (int i = 0; i < m5Bars.Length; i++)
            {
                var bar = m5Bars[i];
                DateTime barCloseUtc = bar.OpenTimeUtc + m5Dur;

                if (i < firstSimBar)
                    continue;
                if (bar.OpenTimeUtc >= simEnd)
                    break;

                CheckDayRollover(bar.OpenTimeUtc);

                bool hadSubBar = false;
                while (m1Cursor < m1Bars.Length && m1Bars[m1Cursor].OpenTimeUtc < barCloseUtc)
                {
                    var sb = m1Bars[m1Cursor];
                    m1Cursor++;
                    if (sb.OpenTimeUtc < bar.OpenTimeUtc)
                        continue;
                    hadSubBar = true;

                    DateTime sbCloseUtc = sb.OpenTimeUtc + m1Dur;
                    CheckDayRollover(sb.OpenTimeUtc);

                    ProcessIntrabar(sb, sbCloseUtc);
                    EvaluateStatsAndProtection();
                    EnforceHardFlattens(sbCloseUtc);
                }

                if (!hadSubBar)
                {
                    if (openPositions.Count > 0) fallbackBars++;
                    ProcessIntrabar(bar, barCloseUtc);
                    EvaluateStatsAndProtection();
                    EnforceHardFlattens(barCloseUtc);
                }

                CheckDayRollover(barCloseUtc);
                lastBid = bar.Close;
                lastAsk = lastBid + costs.FixedSpreadPrice;

                if (barsSinceLastTrade < 1_000_000)
                    barsSinceLastTrade++;

                if (i < minM5Ready || !double.IsFinite(m5Atr[i]) || m5Atr[i] <= 0.0)
                    continue;

                // Closed-bar trailing stop
                if (p.TrailingTriggerRR > 0.0 && openPositions.Count > 0)
                {
                    int trailNeed = Math.Max(1, p.TrailingLookbackBars);
                    int trailStart = Math.Max(0, i - trailNeed + 1);
                    trailSlice.Clear();
                    for (int tb = trailStart; tb <= i; tb++)
                        trailSlice.Add(m5Bars[tb]);

                    for (int k = 0; k < openPositions.Count; k++)
                    {
                        var pos = openPositions[k];
                        if (pos.InitialRiskPrice <= 0.0) continue;

                        double barFavDist = pos.Direction == TradeType.Buy ? bar.High - pos.EntryPrice : pos.EntryPrice - bar.Low;
                        if (double.IsFinite(barFavDist))
                            pos.MaxFavorableR = Math.Max(pos.MaxFavorableR, barFavDist / pos.InitialRiskPrice);

                        if (SndScalpingStrategyCore.TryComputeTrailingStop(
                                pos.Direction, pos.EntryPrice, pos.CurrentStopLoss, pos.InitialRiskPrice,
                                pos.MaxFavorableR, bar.Close, lastBid, lastAsk, trailSlice, m5Atr[i],
                                costs.TickSize, p, out double newSl))
                        {
                            pos.CurrentStopLoss = newSl;
                            bool isBeOrBetter = pos.Direction == TradeType.Buy ? newSl >= pos.EntryPrice : newSl <= pos.EntryPrice;
                            if (isBeOrBetter) pos.BreakevenMoved = true;
                        }
                    }
                }

                // Advance monotonic HTF cursors
                while (h1Cursor + 1 < h1Bars.Length && h1Bars[h1Cursor + 1].OpenTimeUtc + h1Dur <= barCloseUtc)
                    h1Cursor++;
                while (m15Cursor + 1 < m15Bars.Length && m15Bars[m15Cursor + 1].OpenTimeUtc + m15Dur <= barCloseUtc)
                    m15Cursor++;

                if (h1Cursor < p.H1EmaPeriod + 5 || m15Cursor < p.AtrPeriod + 15)
                    continue;

                bool slotBlocked = openPositions.Count >= Math.Max(1, p.MaxConcurrentPositions);
                if (slotBlocked && p.EnableBreakevenPyramidAddon && openPositions.Count < Math.Max(1, p.MaxConcurrentPositions) + 1)
                {
                    bool allBe = true;
                    for (int k = 0; k < openPositions.Count; k++)
                    {
                        if (!openPositions[k].BreakevenMoved) { allBe = false; break; }
                    }
                    if (allBe) slotBlocked = false;
                }

                if (protection.IsLossHalted || protection.IsTargetLocked || protection.IsHardCapHit || protection.IsGreenDayFloorHit ||
                    slotBlocked ||
                    tradesToday >= p.MaxTradesPerDay ||
                    (p.MinBarsBetweenTrades > 0 && barsSinceLastTrade < p.MinBarsBetweenTrades) ||
                    consecLosses >= p.MaxConsecutiveLosses ||
                    !SndScalpingStrategyCore.IsWithinEntryWindowUtc(barCloseUtc, p.SessionStartHourVn, p.SessionEndHourVn, p.EntryCutoffMinutesBeforeEnd, p.BlackoutStartHourVn, p.BlackoutEndHourVn))
                {
                    continue;
                }

                if (h1Cursor != cachedH1Cursor)
                {
                    cachedH1Cursor = h1Cursor;
                    int h1Take = Math.Min(h1Cursor + 1, Math.Max(p.H1EmaPeriod + 20, 120));
                    h1Slice.Clear();
                    for (int h = h1Cursor - h1Take + 1; h <= h1Cursor; h++)
                        h1Slice.Add(h1Bars[h]);
                    cachedH1Bias = SndScalpingStrategyCore.EvaluateH1Bias(h1Slice, p);
                }

                int m15Take = Math.Min(m15Cursor + 1, Math.Max(p.MaxZoneAgeBarsM15 + 30, 260));
                m15Slice.Clear();
                for (int m15 = m15Cursor - m15Take + 1; m15 <= m15Cursor; m15++)
                    m15Slice.Add(m15Bars[m15]);

                int m5Take = Math.Min(i + 1, Math.Max(p.MaxZoneAgeBarsM5 + 30, 220));
                m5Slice.Clear();
                for (int m5 = i - m5Take + 1; m5 <= i; m5++)
                    m5Slice.Add(m5Bars[m5]);

                var zones = SndScalpingStrategyCore.BuildActiveZoneInventory(m15Slice, m5Slice, cachedH1Bias, tradedZoneIds, p);
                var signal = SndScalpingStrategyCore.EvaluateM5Trigger(m5Slice, zones, cachedH1Bias, m5Atr[i], lastAsk, lastBid, lastAsk, p);
                if (signal == null && p.EnableBaseBreakoutSetup)
                    signal = SndScalpingStrategyCore.TryEvaluateBaseBreakout(m5Slice, cachedH1Bias, m5Atr[i], lastBid, lastAsk, p);

                if (signal == null)
                    continue;
                if (openPositions.Count > 0 && openPositions[0].Direction != signal.Direction)
                    continue;

                funnel.SignalsGenerated++;

                if (!SndScalpingStrategyCore.PassesSpreadGate(lastAsk, lastBid, m5Atr[i], p.MaxSpreadAtr, p.MaxAbsoluteSpreadPrice, out _))
                {
                    funnel.SkipSpread++;
                    continue;
                }

                double fillEntry = signal.Direction == TradeType.Buy
                    ? lastAsk + costs.AdverseSlippagePrice
                    : lastBid - costs.AdverseSlippagePrice;

                double effectiveRisk = SndScalpingStrategyCore.GetEffectiveRiskPercent(balance, p);
                double freeMargin = Math.Max(0.0, ComputeEquity() - ComputeUsedMargin(openPositions, costs));
                var sizing = SndScalpingStrategyCore.CalculateOrderSizing(
                    signal.Direction, fillEntry, signal.RawStopLossPrice, m5Atr[i],
                    p.MinSlPrice, p.MaxSlAtr, p.TargetRR, balance, effectiveRisk,
                    costs.PipSize, costs.PipValue, costs.TickSize,
                    costs.VolumeMin, costs.VolumeMax, costs.VolumeStep, freeMargin,
                    v => SndScalpingStrategyCore.FloorToStep(v, costs.VolumeStep),
                    (dir, vol) => (vol * fillEntry) / costs.Leverage,
                    signal.ZoneTier, signal.TriggerKind, signal.ZoneId);

                if (!sizing.IsValid)
                {
                    funnel.SkipSizingOrMargin++;
                    continue;
                }

                double entryComm = ComputeCommission(fillEntry, sizing.VolumeInUnits, costs);
                balance -= entryComm;
                dailyRealizedProfit -= entryComm;

                var simPos = new SimPosition
                {
                    PositionId = nextPosId++,
                    ZoneTier = signal.ZoneTier,
                    TriggerKind = signal.TriggerKind,
                    ZoneId = signal.ZoneId,
                    Direction = signal.Direction,
                    EntryTimeUtc = barCloseUtc,
                    EntryPrice = fillEntry,
                    InitialStopLoss = sizing.StopLossPrice,
                    CurrentStopLoss = sizing.StopLossPrice,
                    TakeProfitPrice = sizing.TakeProfitPrice,
                    InitialRiskPrice = sizing.SlDistancePrice,
                    InitialVolume = sizing.VolumeInUnits,
                    RemainingVolume = sizing.VolumeInUnits,
                    EntryCommissionTotal = entryComm,
                    EntryCommissionRemaining = entryComm,
                    TotalCommissionPaid = entryComm
                };

                openPositions.Add(simPos);
                funnel.Executed++;
                activeTradingDays.Add(curTradingDateVn);
                tradesToday++;
                barsSinceLastTrade = 0;
                if (!string.IsNullOrEmpty(signal.ZoneId))
                    tradedZoneIds.Add(signal.ZoneId);
            }

            if (openPositions.Count > 0)
            {
                DateTime endMark = m5Bars.Length > 0 ? m5Bars[^1].OpenTimeUtc + m5Dur : simEnd;
                CloseAllOpen(endMark < simEnd ? endMark : simEnd, "END_OF_DATA");
            }

            EvaluateStatsAndProtection();

            return BuildResult(
                label, simStart, simEnd, costs.StartingBalance, balance, ComputeEquity(),
                trades, funnel, maxConsecLossesObserved, killSwitchTriggers, targetLockDays,
                hardCapDays, greenFloorDays, activeTradingDays.Count,
                maxDailyDdPct, maxOverallLossFromStartPct, maxPeakToTroughPct, fallbackBars);
        }

        private static double ComputeUsedMargin(List<SimPosition> open, SimulationCostModel costs)
        {
            double used = 0.0;
            for (int i = 0; i < open.Count; i++)
                used += (open[i].RemainingVolume * open[i].EntryPrice) / costs.Leverage;
            return used;
        }

        private static double ComputeGrossProfit(TradeType dir, double entry, double exit, double vol, SimulationCostModel costs)
        {
            double diff = dir == TradeType.Buy ? exit - entry : entry - exit;
            return (diff / costs.PipSize) * costs.PipValue * vol;
        }

        private static double ComputeCommission(double price, double vol, SimulationCostModel costs)
        {
            return vol * price * (costs.CommissionPercentPerSide / 100.0);
        }

        private static BacktestResult BuildResult(
            string label,
            DateTime startUtc,
            DateTime endUtc,
            double startBal,
            double endBal,
            double endEq,
            List<TradeRecord> trades,
            FunnelCounters funnel,
            int maxConsecLosses,
            int killSwitchTriggers,
            int targetLockDays,
            int hardCapDays,
            int greenFloorDays,
            int tradingDaysCount,
            double maxDailyDdPct,
            double maxOverallLossPct,
            double maxPeakToTroughPct,
            int fallbackBars)
        {
            double grossProfit = 0.0;
            double grossLoss = 0.0;
            double totalComm = 0.0;
            double totalR = 0.0;
            int wins = 0;
            int losses = 0;
            int longs = 0;
            int shorts = 0;

            foreach (var t in trades)
            {
                if (t.Direction == TradeType.Buy) longs++; else shorts++;
                totalComm += t.Commission;
                totalR += t.RealizedR;
                if (t.NetProfit > 0.0) { wins++; grossProfit += t.NetProfit; }
                else { losses++; grossLoss += Math.Abs(t.NetProfit); }
            }

            double netProfit = endEq - startBal;
            int total = trades.Count;
            double pf = grossLoss > 0.0 ? grossProfit / grossLoss : (grossProfit > 0.0 ? 99.99 : 0.0);

            // Compute 30-day rolling challenge pass metrics
            double best30 = 0.0;
            double sum30 = 0.0;
            int s1Pass = 0;
            int s2Pass = 0;
            int winCount = 0;
            if ((endUtc - startUtc).TotalDays >= 30.0 && startBal > 0.0)
            {
                best30 = double.MinValue;
                for (DateTime wStart = startUtc.Date; wStart.AddDays(30) <= endUtc.Date; wStart = wStart.AddDays(1))
                {
                    DateTime wEnd = wStart.AddDays(30);
                    double wPnl = 0.0;
                    for (int t = 0; t < trades.Count; t++)
                    {
                        if (trades[t].CloseTimeUtc >= wStart && trades[t].CloseTimeUtc < wEnd)
                            wPnl += trades[t].NetProfit;
                    }
                    double roi30 = (wPnl / startBal) * 100.0;
                    if (roi30 > best30) best30 = roi30;
                    sum30 += roi30;
                    if (roi30 >= 10.0) s1Pass++;
                    if (roi30 >= 5.0) s2Pass++;
                    winCount++;
                }
            }

            return new BacktestResult
            {
                Label = label,
                StartUtc = startUtc,
                EndUtc = endUtc,
                StartingBalance = startBal,
                EndingBalance = endBal,
                EndingEquity = endEq,
                NetProfit = netProfit,
                RoiPercent = startBal > 0.0 ? (netProfit / startBal) * 100.0 : 0.0,
                TotalCommissions = totalComm,
                TotalTrades = total,
                WinningTrades = wins,
                LosingTrades = losses,
                WinRatePercent = total > 0 ? (wins * 100.0) / total : 0.0,
                ProfitFactor = pf,
                TotalNetR = totalR,
                ExpectancyR = total > 0 ? totalR / total : 0.0,
                LongTrades = longs,
                ShortTrades = shorts,
                MaxConsecutiveLosses = maxConsecLosses,
                KillSwitchTriggers = killSwitchTriggers,
                TargetLockDays = targetLockDays,
                HardCapDays = hardCapDays,
                GreenFloorDays = greenFloorDays,
                TradingDaysCount = tradingDaysCount,
                MaxDailyEquityDrawdownPercent = maxDailyDdPct,
                MaxOverallLossFromStartPercent = maxOverallLossPct,
                MaxPeakToTroughEquityDrawdownPercent = maxPeakToTroughPct,
                Ftmo5PctDailyBreach = maxDailyDdPct >= 5.0 ? 1 : 0,
                Ftmo10PctOverallBreach = maxOverallLossPct >= 10.0 ? 1 : 0,
                FallbackBarCount = fallbackBars,
                Best30DayRoiPercent = winCount > 0 ? best30 : 0.0,
                Avg30DayRoiPercent = winCount > 0 ? sum30 / winCount : 0.0,
                Step1PassWindows = s1Pass,
                Step2PassWindows = s2Pass,
                TotalRollingWindows = winCount,
                Funnel = funnel,
                Trades = trades,
                ByTier = GroupTrades(trades, t => t.ZoneTier.ToString()),
                ByTrigger = GroupTrades(trades, t => t.TriggerKind.ToString()),
                ByVnHour = GroupTrades(trades, t => t.EntryVnHour.ToString("00", CultureInfo.InvariantCulture) + ":00 VN"),
                ByMonth = GroupTrades(trades, t => t.EntryTimeUtc.ToString("yyyy-MM", CultureInfo.InvariantCulture))
            };
        }

        private static List<BucketBreakdown> GroupTrades(List<TradeRecord> trades, Func<TradeRecord, string> keyFn)
        {
            var dict = new Dictionary<string, BucketBreakdown>(StringComparer.Ordinal);
            foreach (var t in trades)
            {
                string key = keyFn(t);
                if (!dict.TryGetValue(key, out var b))
                {
                    b = new BucketBreakdown { Key = key };
                    dict[key] = b;
                }
                b.Trades++;
                if (t.NetProfit > 0.0) { b.Wins++; b.GrossProfit += t.NetProfit; }
                else b.GrossLoss += Math.Abs(t.NetProfit);
                b.NetProfit += t.NetProfit;
                b.NetR += t.RealizedR;
            }
            return dict.Values.OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
        }
    }
}
