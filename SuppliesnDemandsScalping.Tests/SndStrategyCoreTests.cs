using System;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.Robots;
using Xunit;

namespace SuppliesnDemandsScalping.Tests
{
    public class SndStrategyCoreTests
    {
        [Fact]
        public void ResolveLastClosedBarOffset_ChecksElapsedDuration()
        {
            var barOpen = new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);
            var dur = TimeSpan.FromMinutes(5);

            Assert.Equal(0, SndScalpingStrategyCore.ResolveLastClosedBarOffset(barOpen, barOpen.AddMinutes(5), dur));
            Assert.Equal(1, SndScalpingStrategyCore.ResolveLastClosedBarOffset(barOpen, barOpen.AddMinutes(4), dur));
        }

        [Fact]
        public void VietnamSchedule_MapsUtcToUtcPlus7_AndEnforcesCutoffAndHardClose()
        {
            // 09:00 VN = 02:00 UTC (Monday)
            var vn0900 = new DateTime(2026, 5, 4, 2, 0, 0, DateTimeKind.Utc);
            // 18:44 VN = 11:44 UTC
            var vn1844 = new DateTime(2026, 5, 4, 11, 44, 0, DateTimeKind.Utc);
            // 18:45 VN = 11:45 UTC (Entry cutoff)
            var vn1845 = new DateTime(2026, 5, 4, 11, 45, 0, DateTimeKind.Utc);
            // 19:00 VN = 12:00 UTC (Hard close)
            var vn1900 = new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

            Assert.True(SndScalpingStrategyCore.IsWithinEntryWindowUtc(vn0900, 9, 19, 15));
            Assert.True(SndScalpingStrategyCore.IsWithinEntryWindowUtc(vn1844, 9, 19, 15));
            Assert.False(SndScalpingStrategyCore.IsWithinEntryWindowUtc(vn1845, 9, 19, 15));
            Assert.False(SndScalpingStrategyCore.IsSessionHardCloseTimeUtc(vn1845, 9, 19));
            Assert.True(SndScalpingStrategyCore.IsSessionHardCloseTimeUtc(vn1900, 9, 19));

            var bounds = SndScalpingStrategyCore.GetVietnamTradingDayBoundsUtc(vn0900);
            Assert.Equal(new DateTime(2026, 5, 4), bounds.TradingDateVn);
            Assert.Equal(new DateTime(2026, 5, 3, 17, 0, 0, DateTimeKind.Utc), bounds.DayStartUtc);
        }

        [Fact]
        public void EvaluateH1Bias_IdentifiesBullishAndBearishTrends()
        {
            var p = new SndStrategyParams { H1EmaPeriod = 10, AtrPeriod = 14, H1SwingLookback = 6 };
            var bullBars = new List<BarSnapshot>();
            var t0 = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            for (int i = 0; i < 40; i++)
            {
                double px = 4000.0 + i * 2.0 + (i % 5 == 2 ? 3.0 : (i % 5 == 4 ? -1.0 : 0.0));
                bullBars.Add(new BarSnapshot
                {
                    OpenTimeUtc = t0.AddHours(i),
                    Open = px - 1.0,
                    High = px + 2.0,
                    Low = px - 2.0,
                    Close = px
                });
            }

            var res = SndScalpingStrategyCore.EvaluateH1Bias(bullBars, p);
            Assert.Equal(BiasDirection.Bullish, res.Direction);
            Assert.True(double.IsFinite(res.EmaValue));
        }

        [Fact]
        public void DetectZonesForSeries_DetectsFreshDemandWithFvgAndBos_AndInvalidatesOnDistalClose()
        {
            var p = new SndStrategyParams
            {
                AtrPeriod = 14,
                MaxBaseCandles = 1,
                MaxBaseBodyAtr = 0.80,
                MinZoneWidthAtr = 0.20,
                MaxZoneWidthAtr = 2.00,
                MinDepartureBodyAtr = 1.20,
                MinDepartureBodyRatio = 0.60,
                RequireFvg = true,
                RequireBos = true,
                BosLookbackBars = 6,
                MaxZoneTouches = 1,
                MaxZoneAgeBarsM15 = 100
            };

            var bars = new List<BarSnapshot>();
            var t0 = new DateTime(2026, 5, 4, 0, 0, 0, DateTimeKind.Utc);
            // Warmup 22 flat bars around 4000 (ATR ~ 4.0)
            for (int i = 0; i < 22; i++)
            {
                bars.Add(new BarSnapshot
                {
                    OpenTimeUtc = t0.AddMinutes(i * 15),
                    Open = 4000.0,
                    High = 4002.0,
                    Low = 3998.0,
                    Close = 4000.5
                });
            }

            // Base candle (idx 22): compact body, low 3997, high 4001 -> c1 for FVG
            bars.Add(new BarSnapshot
            {
                OpenTimeUtc = t0.AddMinutes(22 * 15),
                Open = 4000.0,
                High = 4001.0,
                Low = 3997.0,
                Close = 3999.0
            });

            // Departure candle (idx 23): explosive bullish body >= 1.2 * 4 = 4.8, closes above prior highs 4002
            bars.Add(new BarSnapshot
            {
                OpenTimeUtc = t0.AddMinutes(23 * 15),
                Open = 3999.5,
                High = 4009.0,
                Low = 3999.0,
                Close = 4008.0
            });

            // Follow-through candle (idx 24): c3.Low (4004) > c1.High (4001) => FVG!
            bars.Add(new BarSnapshot
            {
                OpenTimeUtc = t0.AddMinutes(24 * 15),
                Open = 4008.0,
                High = 4011.0,
                Low = 4004.0,
                Close = 4010.0
            });

            double[] atr = SndScalpingStrategyCore.ComputeWilderAtr(bars, p.AtrPeriod);
            var zones = SndScalpingStrategyCore.DetectZonesForSeries(bars, atr, ZoneTier.M15Primary, p.MaxZoneAgeBarsM15, null, p);

            Assert.Single(zones);
            Assert.True(zones[0].IsDemand);
            Assert.Equal(4000.0, zones[0].Proximal, 4);
            Assert.Equal(3997.0, zones[0].Distal, 4);
            Assert.True(zones[0].HasFvg);
            Assert.True(zones[0].HasBos);

            // Now append a bar that closes below Distal (3997.0) -> zone must be invalidated
            bars.Add(new BarSnapshot
            {
                OpenTimeUtc = t0.AddMinutes(25 * 15),
                Open = 4000.0,
                High = 4001.0,
                Low = 3995.0,
                Close = 3996.0
            });
            atr = SndScalpingStrategyCore.ComputeWilderAtr(bars, p.AtrPeriod);
            var afterBreak = SndScalpingStrategyCore.DetectZonesForSeries(bars, atr, ZoneTier.M15Primary, p.MaxZoneAgeBarsM15, null, p);
            Assert.Empty(afterBreak);
        }

        [Fact]
        public void EvaluateM5Trigger_FiresBullishEngulfingInsideFreshDemandZone()
        {
            var p = new SndStrategyParams
            {
                EnableH1BiasFilter = true,
                EnableEngulfingTrigger = true,
                MinTriggerBodyRatio = 0.45,
                MaxClosePositionInRange = 0.35,
                ZoneTouchToleranceAtr = 0.15,
                MaxEntryDistanceZoneMult = 1.50,
                SlBufferAtr = 0.25,
                TargetRR = 2.50
            };

            var zone = new SndZone
            {
                Id = "M15_D_TEST",
                Tier = ZoneTier.M15Primary,
                IsDemand = true,
                Proximal = 4000.0,
                Distal = 3996.0,
                ConfirmedAtUtc = new DateTime(2026, 5, 4, 2, 0, 0, DateTimeKind.Utc)
            };

            var h1Bias = new H1BiasResult { Direction = BiasDirection.Bullish };
            var t0 = new DateTime(2026, 5, 4, 3, 0, 0, DateTimeKind.Utc);
            var m5 = new List<BarSnapshot>();
            for (int i = 0; i < 6; i++)
            {
                m5.Add(new BarSnapshot
                {
                    OpenTimeUtc = t0.AddMinutes(i * 5),
                    Open = 4002.0,
                    High = 4003.0,
                    Low = 4001.0,
                    Close = 4002.0
                });
            }
            // Previous bearish dip into zone
            m5.Add(new BarSnapshot
            {
                OpenTimeUtc = t0.AddMinutes(30),
                Open = 4001.5,
                High = 4002.0,
                Low = 3998.5,
                Close = 3999.0
            });
            // Bullish engulfing closing in upper 35%
            m5.Add(new BarSnapshot
            {
                OpenTimeUtc = t0.AddMinutes(35),
                Open = 3998.8,
                High = 4002.6,
                Low = 3998.2,
                Close = 4002.2
            });

            var sig = SndScalpingStrategyCore.EvaluateM5Trigger(
                m5, new List<SndZone> { zone }, h1Bias, 2.0, 4001.5, 4001.2, 4001.5, p);

            Assert.NotNull(sig);
            Assert.Equal(M5TriggerKind.Engulfing, sig.TriggerKind);
            Assert.Equal(TradeType.Buy, sig.Direction);
            Assert.Equal("M15_D_TEST", sig.ZoneId);
            Assert.True(sig.RawStopLossPrice < zone.Distal);
        }

        [Fact]
        public void CalculateOrderSizing_RespectsRiskPercentMinSlAndMarginCap()
        {
            var sizing = SndScalpingStrategyCore.CalculateOrderSizing(
                TradeType.Buy,
                entryPrice: 4000.0,
                rawStopLossPrice: 3997.5, // 2.5 < MinSlPrice 4.0 -> clamped to 4.0
                m5Atr: 3.0,
                minSlPrice: 4.0,
                maxSlAtr: 3.0,
                targetRR: 2.5,
                accountBalance: 100_000.0,
                riskPercent: 0.25,
                pipSize: 1.0,
                pipValue: 1.0,
                tickSize: 0.01,
                volumeMin: 1.0,
                volumeMax: 10000.0,
                volumeStep: 1.0,
                freeMargin: 100_000.0,
                v => SndScalpingStrategyCore.FloorToStep(v, 1.0),
                (dir, vol) => (vol * 4000.0) / 30.0,
                ZoneTier.M15Primary,
                M5TriggerKind.Engulfing,
                "M15_D_1");

            Assert.True(sizing.IsValid);
            Assert.Equal(4.0, sizing.SlDistancePrice, 4);
            Assert.Equal(3996.0, sizing.StopLossPrice, 4);
            Assert.Equal(4010.0, sizing.TakeProfitPrice, 4);
            // $250 risk / $4.00 SL = 62.5 -> floored to 62 units
            Assert.Equal(62.0, sizing.VolumeInUnits, 4);
        }

        [Fact]
        public void EvaluateDailyProtectionState_EnforcesTargetHardCapGreenFloorAndPdll()
        {
            var p = new SndStrategyParams
            {
                DailyProfitTargetPercent = 0.75,
                DailyHardProfitCapPercent = 1.00,
                EnableGreenDayProtection = true,
                GreenDayTriggerPercent = 0.40,
                GreenDayFloorPercent = 0.15,
                MaxDailyLossPercent = 1.00
            };

            // 1. Realized +0.45% arms Green-Day Protection
            var s1 = SndScalpingStrategyCore.EvaluateDailyProtectionState(100_000.0, 450.0, 0.0, false, p);
            Assert.True(s1.IsGreenDayArmed);
            Assert.False(s1.IsGreenDayFloorHit);
            Assert.False(s1.IsTargetLocked);

            // 2. Next trade floats down so TotalPnL = +0.10% <= +0.15% floor -> triggers floor exit!
            var s2 = SndScalpingStrategyCore.EvaluateDailyProtectionState(100_000.0, 450.0, -350.0, true, p);
            Assert.True(s2.IsGreenDayFloorHit);

            // 3. Realized +0.75% locks new entries
            var s3 = SndScalpingStrategyCore.EvaluateDailyProtectionState(100_000.0, 750.0, 0.0, true, p);
            Assert.True(s3.IsTargetLocked);

            // 4. Total +1.00% triggers hard cap
            var s4 = SndScalpingStrategyCore.EvaluateDailyProtectionState(100_000.0, 750.0, 250.0, true, p);
            Assert.True(s4.IsHardCapHit);

            // 5. Total -1.00% triggers PDLL kill switch
            var s5 = SndScalpingStrategyCore.EvaluateDailyProtectionState(100_000.0, -750.0, -250.0, false, p);
            Assert.True(s5.IsLossHalted);
        }

        [Fact]
        public void GetEffectiveRiskPercent_ScalesOnlyWhenProfitCushionReached()
        {
            var p = new SndStrategyParams
            {
                RiskPercent = 0.25,
                EnableProfitCushionScaling = true,
                StartingAccountBalance = 100_000.0,
                ProfitCushionThresholdPercent = 1.50,
                CushionRiskPercent = 0.75
            };

            Assert.Equal(0.25, SndScalpingStrategyCore.GetEffectiveRiskPercent(99_000.0, p), 4);
            Assert.Equal(0.25, SndScalpingStrategyCore.GetEffectiveRiskPercent(101_400.0, p), 4);
            Assert.Equal(0.75, SndScalpingStrategyCore.GetEffectiveRiskPercent(101_500.0, p), 4);
        }

        [Fact]
        public void DetectBreakerFlipZones_FlipsBrokenSupplyIntoDemand()
        {
            var p = new SndStrategyParams
            {
                AtrPeriod = 14,
                MaxBaseBodyAtr = 0.80,
                MinZoneWidthAtr = 0.20,
                MaxZoneWidthAtr = 2.00,
                MinDepartureBodyAtr = 1.10,
                MinDepartureBodyRatio = 0.55,
                BosLookbackBars = 5,
                MaxZoneTouches = 1,
                MaxZoneAgeBarsM15 = 100
            };

            var bars = new List<BarSnapshot>();
            var t0 = new DateTime(2026, 5, 4, 0, 0, 0, DateTimeKind.Utc);
            for (int i = 0; i < 20; i++)
            {
                bars.Add(new BarSnapshot
                {
                    OpenTimeUtc = t0.AddMinutes(i * 15),
                    Open = 4000.0, High = 4002.0, Low = 3998.0, Close = 4000.0
                });
            }

            // Supply base [3999..4003]
            bars.Add(new BarSnapshot { OpenTimeUtc = t0.AddMinutes(20 * 15), Open = 4000.0, High = 4003.0, Low = 3999.0, Close = 4001.0 });
            // Bearish departure from supply
            bars.Add(new BarSnapshot { OpenTimeUtc = t0.AddMinutes(21 * 15), Open = 4000.5, High = 4001.0, Low = 3992.0, Close = 3993.0 });
            // Impulsive bullish break above Distal (4003) -> flips Supply into Bullish Breaker Demand
            bars.Add(new BarSnapshot { OpenTimeUtc = t0.AddMinutes(22 * 15), Open = 3993.5, High = 4006.0, Low = 3993.0, Close = 4005.0 });
            // Consolidation above breaker
            bars.Add(new BarSnapshot { OpenTimeUtc = t0.AddMinutes(23 * 15), Open = 4005.0, High = 4007.0, Low = 4004.0, Close = 4006.0 });
            bars.Add(new BarSnapshot { OpenTimeUtc = t0.AddMinutes(24 * 15), Open = 4006.0, High = 4007.5, Low = 4004.5, Close = 4006.5 });
            bars.Add(new BarSnapshot { OpenTimeUtc = t0.AddMinutes(25 * 15), Open = 4006.5, High = 4008.0, Low = 4005.0, Close = 4007.0 });

            double[] atr = SndScalpingStrategyCore.ComputeWilderAtr(bars, p.AtrPeriod);
            var breakers = SndScalpingStrategyCore.DetectBreakerFlipZones(bars, atr, p.MaxZoneAgeBarsM15, null, p);

            Assert.Single(breakers);
            Assert.Equal(ZoneTier.M15Breaker, breakers[0].Tier);
            Assert.True(breakers[0].IsDemand);
        }

        [Fact]
        public void IsSmartRunnerHardCloseTimeUtc_Enforces2200VnCutoff()
        {
            // 21:59 VN = 14:59 UTC
            var vn2159 = new DateTime(2026, 5, 4, 14, 59, 0, DateTimeKind.Utc);
            // 22:00 VN = 15:00 UTC
            var vn2200 = new DateTime(2026, 5, 4, 15, 0, 0, DateTimeKind.Utc);

            Assert.False(SndScalpingStrategyCore.IsSmartRunnerHardCloseTimeUtc(vn2159, 9, 22));
            Assert.True(SndScalpingStrategyCore.IsSmartRunnerHardCloseTimeUtc(vn2200, 9, 22));
        }
    }
}
