using System;
using System.Collections.Generic;
using cAlgo.Backtesting;
using cAlgo.Robots;
using Xunit;

namespace SuppliesnDemandsScalping.Tests
{
    public class BacktesterTests
    {
        [Fact]
        public void BacktestEngine_ExecutesTradeAndHardClosesAt1900VnTime()
        {
            var t0 = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
            var h1 = new List<BarSnapshot>();
            var m15 = new List<BarSnapshot>();
            var m5 = new List<BarSnapshot>();
            var m1 = new List<BarSnapshot>();

            // Build 90 hours of bullish H1 uptrend
            for (int i = 0; i < 90; i++)
            {
                double px = 4000.0 + i * 1.5;
                h1.Add(new BarSnapshot
                {
                    OpenTimeUtc = t0.AddHours(i),
                    Open = px - 0.5,
                    High = px + 1.5,
                    Low = px - 1.5,
                    Close = px
                });
            }

            // Build M15 bars up to 2026-05-04 13:00 UTC (20:00 VN)
            int m15Count = 90 * 4;
            for (int i = 0; i < m15Count; i++)
            {
                var ts = t0.AddMinutes(i * 15);
                // Normal quiet bars around 4100
                double open = 4100.0;
                double high = 4102.0;
                double low = 4098.0;
                double close = 4100.5;

                // At 2026-05-04 03:00 UTC (10:00 VN), form Demand base + departure + FVG
                if (ts == new DateTime(2026, 5, 4, 3, 0, 0, DateTimeKind.Utc))
                {
                    open = 4100.0; high = 4101.0; low = 4097.0; close = 4099.0;
                }
                else if (ts == new DateTime(2026, 5, 4, 3, 15, 0, DateTimeKind.Utc))
                {
                    open = 4099.5; high = 4109.0; low = 4099.0; close = 4108.0;
                }
                else if (ts == new DateTime(2026, 5, 4, 3, 30, 0, DateTimeKind.Utc))
                {
                    open = 4108.0; high = 4111.0; low = 4104.0; close = 4110.0;
                }
                else if (ts > new DateTime(2026, 5, 4, 3, 30, 0, DateTimeKind.Utc) &&
                         ts < new DateTime(2026, 5, 4, 5, 0, 0, DateTimeKind.Utc))
                {
                    open = 4106.0; high = 4107.0; low = 4105.0; close = 4106.0;
                }
                else if (ts >= new DateTime(2026, 5, 4, 5, 0, 0, DateTimeKind.Utc))
                {
                    open = 4102.0; high = 4103.5; low = 4099.0; close = 4102.5;
                }

                m15.Add(new BarSnapshot
                {
                    OpenTimeUtc = ts,
                    Open = open,
                    High = high,
                    Low = low,
                    Close = close
                });
            }

            // Build M5 bars matching M15 up to 2026-05-04 13:00 UTC
            int m5Count = 90 * 12;
            for (int i = 0; i < m5Count; i++)
            {
                var ts = t0.AddMinutes(i * 5);
                double open = 4106.0;
                double high = 4107.0;
                double low = 4105.0;
                double close = 4106.0;

                if (ts == new DateTime(2026, 5, 4, 5, 0, 0, DateTimeKind.Utc))
                {
                    // Bearish dip into Demand zone (4097..4100.5)
                    open = 4100.5; high = 4100.7; low = 4098.5; close = 4099.0;
                }
                else if (ts == new DateTime(2026, 5, 4, 5, 5, 0, DateTimeKind.Utc))
                {
                    // Bullish engulfing trigger
                    open = 4098.8; high = 4101.0; low = 4098.2; close = 4100.8;
                }
                else if (ts > new DateTime(2026, 5, 4, 5, 5, 0, DateTimeKind.Utc))
                {
                    // Drift sideways inside SL/TP until 19:00 VN (12:00 UTC) hard close
                    open = 4100.8; high = 4101.5; low = 4100.2; close = 4101.0;
                }

                m5.Add(new BarSnapshot
                {
                    OpenTimeUtc = ts,
                    Open = open,
                    High = high,
                    Low = low,
                    Close = close
                });
            }

            var data = new MarketDataSet
            {
                H1Bars = h1.ToArray(),
                M15Bars = m15.ToArray(),
                M5Bars = m5.ToArray(),
                M1Bars = m1.ToArray()
            };

            var cfg = new BacktestConfig
            {
                Params = new SndStrategyParams
                {
                    EnableH1BiasFilter = false,
                    EnableTier2M5Zones = false,
                    MinSlPrice = 4.0,
                    HardCloseAtSessionEnd = true,
                    SessionStartHourVn = 9,
                    SessionEndHourVn = 19
                }
            };

            var res = BacktestEngine.Run(
                data,
                cfg,
                new DateTime(2026, 5, 4, 0, 0, 0, DateTimeKind.Utc),
                new DateTime(2026, 5, 4, 15, 0, 0, DateTimeKind.Utc),
                SimulationCostModel.FtmoDefault,
                "HardCloseParityTest");

            Assert.Single(res.Trades);
            Assert.Equal("VN_1900_SESSION_CLOSE", res.Trades[0].ExitReason);
            Assert.Equal(new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc), res.Trades[0].CloseTimeUtc);
        }
    }
}
