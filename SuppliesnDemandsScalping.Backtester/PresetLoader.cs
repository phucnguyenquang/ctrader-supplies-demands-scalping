using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using cAlgo.Robots;

namespace cAlgo.Backtesting
{
    public static class PresetLoader
    {
        public static BacktestConfig LoadCbotset(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                throw new FileNotFoundException("Preset file not found", path);

            string json = File.ReadAllText(path);
            using JsonDocument doc = JsonDocument.Parse(json);

            var cfg = new BacktestConfig();
            if (doc.RootElement.TryGetProperty("Chart", out JsonElement chart) &&
                chart.TryGetProperty("Period", out JsonElement periodEl))
            {
                cfg.PrimaryTimeFrame = periodEl.GetString() ?? cfg.PrimaryTimeFrame;
            }

            if (!doc.RootElement.TryGetProperty("Parameters", out JsonElement pEl))
                return cfg;

            var p = cfg.Params;

            p.SessionStartHourVn = GetInt(pEl, "SessionStartHourVn", p.SessionStartHourVn);
            p.SessionEndHourVn = GetInt(pEl, "SessionEndHourVn", p.SessionEndHourVn);
            p.EntryCutoffMinutesBeforeEnd = GetInt(pEl, "EntryCutoffMinutesBeforeEnd", p.EntryCutoffMinutesBeforeEnd);
            p.HardCloseAtSessionEnd = GetBool(pEl, "HardCloseAtSessionEnd", p.HardCloseAtSessionEnd);
            p.BlackoutStartHourVn = GetInt(pEl, "BlackoutStartHourVn", p.BlackoutStartHourVn);
            p.BlackoutEndHourVn = GetInt(pEl, "BlackoutEndHourVn", p.BlackoutEndHourVn);

            p.EnableH1BiasFilter = GetBool(pEl, "EnableH1BiasFilter", p.EnableH1BiasFilter);
            p.H1FastEmaPeriod = GetInt(pEl, "H1FastEmaPeriod", p.H1FastEmaPeriod);
            p.H1EmaPeriod = GetInt(pEl, "H1EmaPeriod", p.H1EmaPeriod);
            p.RequireH1DualEmaAlignment = GetBool(pEl, "RequireH1DualEmaAlignment", p.RequireH1DualEmaAlignment);
            p.H1SwingLookback = GetInt(pEl, "H1SwingLookback", p.H1SwingLookback);
            p.AllowH1ExtremeCounterTrend = GetBool(pEl, "AllowH1ExtremeCounterTrend", p.AllowH1ExtremeCounterTrend);
            p.EnableTier1M15Zones = GetBool(pEl, "EnableTier1M15Zones", p.EnableTier1M15Zones);
            p.EnableTier2M5Zones = GetBool(pEl, "EnableTier2M5Zones", p.EnableTier2M5Zones);
            p.AtrPeriod = GetInt(pEl, "AtrPeriod", p.AtrPeriod);
            p.MaxBaseCandles = GetInt(pEl, "MaxBaseCandles", p.MaxBaseCandles);
            p.MaxBaseBodyAtr = GetDouble(pEl, "MaxBaseBodyAtr", p.MaxBaseBodyAtr);
            p.MinZoneWidthAtr = GetDouble(pEl, "MinZoneWidthAtr", p.MinZoneWidthAtr);
            p.MaxZoneWidthAtr = GetDouble(pEl, "MaxZoneWidthAtr", p.MaxZoneWidthAtr);
            p.MinDepartureBodyAtr = GetDouble(pEl, "MinDepartureBodyAtr", p.MinDepartureBodyAtr);
            p.MinDepartureBodyRatio = GetDouble(pEl, "MinDepartureBodyRatio", p.MinDepartureBodyRatio);
            p.AllowTwoBarDisplacement = GetBool(pEl, "AllowTwoBarDisplacement", p.AllowTwoBarDisplacement);
            p.RequireFvg = GetBool(pEl, "RequireFvg", p.RequireFvg);
            p.RequireBos = GetBool(pEl, "RequireBos", p.RequireBos);
            p.RequireBothFvgAndBos = GetBool(pEl, "RequireBothFvgAndBos", p.RequireBothFvgAndBos);
            p.BosLookbackBars = GetInt(pEl, "BosLookbackBars", p.BosLookbackBars);
            p.MaxZoneTouches = GetInt(pEl, "MaxZoneTouches", p.MaxZoneTouches);
            p.MaxZoneAgeBarsM15 = GetInt(pEl, "MaxZoneAgeBarsM15", p.MaxZoneAgeBarsM15);
            p.MaxZoneAgeBarsM5 = GetInt(pEl, "MaxZoneAgeBarsM5", p.MaxZoneAgeBarsM5);

            p.EnableEngulfingTrigger = GetBool(pEl, "EnableEngulfingTrigger", p.EnableEngulfingTrigger);
            p.EnableRejectionTrigger = GetBool(pEl, "EnableRejectionTrigger", p.EnableRejectionTrigger);
            p.EnableMicroChochTrigger = GetBool(pEl, "EnableMicroChochTrigger", p.EnableMicroChochTrigger);
            p.EnableFvgRetestTrigger = GetBool(pEl, "EnableFvgRetestTrigger", p.EnableFvgRetestTrigger);
            p.MinTriggerBodyRatio = GetDouble(pEl, "MinTriggerBodyRatio", p.MinTriggerBodyRatio);
            p.MinRejectionWickRatio = GetDouble(pEl, "MinRejectionWickRatio", p.MinRejectionWickRatio);
            p.MaxClosePositionInRange = GetDouble(pEl, "MaxClosePositionInRange", p.MaxClosePositionInRange);
            p.MicroChochLookbackBars = GetInt(pEl, "MicroChochLookbackBars", p.MicroChochLookbackBars);
            p.ZoneTouchToleranceAtr = GetDouble(pEl, "ZoneTouchToleranceAtr", p.ZoneTouchToleranceAtr);
            p.MaxEntryDistanceZoneMult = GetDouble(pEl, "MaxEntryDistanceZoneMult", p.MaxEntryDistanceZoneMult);
            p.MaxSpreadAtr = GetDouble(pEl, "MaxSpreadAtr", p.MaxSpreadAtr);
            p.MaxAbsoluteSpreadPrice = GetDouble(pEl, "MaxAbsoluteSpreadPrice", p.MaxAbsoluteSpreadPrice);

            p.SlBufferAtr = GetDouble(pEl, "SlBufferAtr", p.SlBufferAtr);
            p.MinSlPrice = GetDouble(pEl, "MinSlPrice", p.MinSlPrice);
            p.MaxSlAtr = GetDouble(pEl, "MaxSlAtr", p.MaxSlAtr);
            p.TargetRR = GetDouble(pEl, "TargetRR", p.TargetRR);
            p.PartialCloseRR = GetDouble(pEl, "PartialCloseRR", p.PartialCloseRR);
            p.PartialClosePercent = GetDouble(pEl, "PartialClosePercent", p.PartialClosePercent);
            p.BreakevenTriggerRR = GetDouble(pEl, "BreakevenTriggerRR", p.BreakevenTriggerRR);
            p.BreakevenBufferTicks = GetInt(pEl, "BreakevenBufferTicks", p.BreakevenBufferTicks);
            p.TrailingTriggerRR = GetDouble(pEl, "TrailingTriggerRR", p.TrailingTriggerRR);
            p.TrailingLookbackBars = GetInt(pEl, "TrailingLookbackBars", p.TrailingLookbackBars);

            p.RiskPercent = GetDouble(pEl, "RiskPercent", p.RiskPercent);
            p.MaxTradesPerDay = GetInt(pEl, "MaxTradesPerDay", p.MaxTradesPerDay);
            p.MaxConcurrentPositions = GetInt(pEl, "MaxConcurrentPositions", p.MaxConcurrentPositions);
            p.MaxConsecutiveLosses = GetInt(pEl, "MaxConsecutiveLosses", p.MaxConsecutiveLosses);
            p.MinBarsBetweenTrades = GetInt(pEl, "MinBarsBetweenTrades", p.MinBarsBetweenTrades);
            p.DailyProfitTargetPercent = GetDouble(pEl, "DailyProfitTargetPercent", p.DailyProfitTargetPercent);
            p.DailyHardProfitCapPercent = GetDouble(pEl, "DailyHardProfitCapPercent", p.DailyHardProfitCapPercent);
            p.EnableGreenDayProtection = GetBool(pEl, "EnableGreenDayProtection", p.EnableGreenDayProtection);
            p.GreenDayTriggerPercent = GetDouble(pEl, "GreenDayTriggerPercent", p.GreenDayTriggerPercent);
            p.GreenDayFloorPercent = GetDouble(pEl, "GreenDayFloorPercent", p.GreenDayFloorPercent);
            p.MaxDailyLossPercent = GetDouble(pEl, "MaxDailyLossPercent", p.MaxDailyLossPercent);
            p.BotLabel = GetString(pEl, "BotLabel", p.BotLabel);

            p.EnableChartVisuals = GetBool(pEl, "EnableChartVisuals", p.EnableChartVisuals);
            p.MaxDisplayedZones = GetInt(pEl, "MaxDisplayedZones", p.MaxDisplayedZones);
            p.ShowHudAtTopRight = GetBool(pEl, "ShowHudAtTopRight", p.ShowHudAtTopRight);

            p.EnableBreakerFlipZones = GetBool(pEl, "EnableBreakerFlipZones", p.EnableBreakerFlipZones);
            p.EnableBaseBreakoutSetup = GetBool(pEl, "EnableBaseBreakoutSetup", p.EnableBaseBreakoutSetup);
            p.CompressionBars = GetInt(pEl, "CompressionBars", p.CompressionBars);
            p.CompressionMaxBarAtr = GetDouble(pEl, "CompressionMaxBarAtr", p.CompressionMaxBarAtr);
            p.CompressionMinBreakoutAtr = GetDouble(pEl, "CompressionMinBreakoutAtr", p.CompressionMinBreakoutAtr);
            p.EnableBreakevenPyramidAddon = GetBool(pEl, "EnableBreakevenPyramidAddon", p.EnableBreakevenPyramidAddon);
            p.EnableProfitCushionScaling = GetBool(pEl, "EnableProfitCushionScaling", p.EnableProfitCushionScaling);
            p.StartingAccountBalance = GetDouble(pEl, "StartingAccountBalance", p.StartingAccountBalance);
            p.ProfitCushionThresholdPercent = GetDouble(pEl, "ProfitCushionThresholdPercent", p.ProfitCushionThresholdPercent);
            p.CushionRiskPercent = GetDouble(pEl, "CushionRiskPercent", p.CushionRiskPercent);
            p.EnableSmartSessionEndRunner = GetBool(pEl, "EnableSmartSessionEndRunner", p.EnableSmartSessionEndRunner);
            p.SmartRunnerMinProfitR = GetDouble(pEl, "SmartRunnerMinProfitR", p.SmartRunnerMinProfitR);
            p.SmartRunnerLockR = GetDouble(pEl, "SmartRunnerLockR", p.SmartRunnerLockR);
            p.RunnerHardCloseHourVn = GetInt(pEl, "RunnerHardCloseHourVn", p.RunnerHardCloseHourVn);

            return cfg;
        }

        private static string GetString(JsonElement p, string name, string fallback)
        {
            if (!p.TryGetProperty(name, out JsonElement val))
                return fallback;
            return val.ValueKind == JsonValueKind.String ? val.GetString() ?? fallback : val.ToString();
        }

        private static int GetInt(JsonElement p, string name, int fallback)
        {
            if (!p.TryGetProperty(name, out JsonElement val))
                return fallback;
            if (val.ValueKind == JsonValueKind.Number && val.TryGetInt32(out int num))
                return num;
            return int.TryParse(val.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                ? parsed
                : fallback;
        }

        private static double GetDouble(JsonElement p, string name, double fallback)
        {
            if (!p.TryGetProperty(name, out JsonElement val))
                return fallback;
            if (val.ValueKind == JsonValueKind.Number && val.TryGetDouble(out double num))
                return num;
            return double.TryParse(val.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
                ? parsed
                : fallback;
        }

        private static bool GetBool(JsonElement p, string name, bool fallback)
        {
            if (!p.TryGetProperty(name, out JsonElement val))
                return fallback;
            if (val.ValueKind == JsonValueKind.True) return true;
            if (val.ValueKind == JsonValueKind.False) return false;
            return bool.TryParse(val.ToString(), out bool parsed) ? parsed : fallback;
        }
    }
}
