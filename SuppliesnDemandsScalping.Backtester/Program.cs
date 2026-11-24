using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using cAlgo.Robots;

namespace cAlgo.Backtesting
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                PrintUsage();
                return 1;
            }

            string cmd = args[0].ToLowerInvariant();
            var opts = ParseOptions(args, 1);

            try
            {
                return cmd switch
                {
                    "evaluate" => RunEvaluate(opts),
                    "sweep" => RunSweep(opts),
                    "run" => RunSingle(opts),
                    _ => PrintUnknown(cmd)
                };
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("ERROR: " + ex.Message);
                Console.Error.WriteLine(ex.StackTrace);
                return 2;
            }
        }

        private static int RunEvaluate(Dictionary<string, string> opts)
        {
            string dataDir = GetOpt(opts, "data-dir", Path.Combine("..", "SCALPING", "data"));
            string presetsDir = GetOpt(opts, "presets-dir", "presets");
            var data = CsvBarLoader.LoadFromDirectory(dataDir);

            DateTime fullStart = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc);
            DateTime fullEnd = new DateTime(2026, 11, 21, 0, 0, 0, DateTimeKind.Utc);
            DateTime splitUtc = new DateTime(2026, 7, 24, 0, 0, 0, DateTimeKind.Utc);

            var costs = SimulationCostModel.FtmoDefault;
            if (!Directory.Exists(presetsDir) || Directory.GetFiles(presetsDir, "*.cbotset").Length == 0)
            {
                var cfg = new BacktestConfig();
                EvaluateConfig("DefaultParams", data, cfg, fullStart, splitUtc, fullEnd, costs);
                return 0;
            }

            var presetFiles = Directory.GetFiles(presetsDir, "*.cbotset");
            Array.Sort(presetFiles, StringComparer.Ordinal);
            foreach (var path in presetFiles)
            {
                var cfg = PresetLoader.LoadCbotset(path);
                string name = Path.GetFileNameWithoutExtension(path);
                EvaluateConfig(name, data, cfg, fullStart, splitUtc, fullEnd, costs);
            }

            return 0;
        }

        private static void EvaluateConfig(
            string name,
            MarketDataSet data,
            BacktestConfig cfg,
            DateTime fullStart,
            DateTime splitUtc,
            DateTime fullEnd,
            SimulationCostModel costs)
        {
            var resFull = BacktestEngine.Run(data, cfg, fullStart, fullEnd, costs, $"{name} [FULL]");
            var resIs = BacktestEngine.Run(data, cfg, fullStart, splitUtc, costs, $"{name} [IS 70%]");
            var resOos = BacktestEngine.Run(data, cfg, splitUtc, fullEnd, costs, $"{name} [OOS 30%]");
            var resStress = BacktestEngine.Run(data, cfg, fullStart, fullEnd, SimulationCostModel.FtmoStress, $"{name} [STRESS]");

            Console.WriteLine(ReportFormatter.FormatSummary(resFull));
            Console.WriteLine(ReportFormatter.FormatBreakdowns(resFull));
            Console.WriteLine(ReportFormatter.FormatSummary(resIs));
            Console.WriteLine(ReportFormatter.FormatSummary(resOos));
            Console.WriteLine(ReportFormatter.FormatSummary(resStress));
            Console.WriteLine(new string('-', 88));
        }

        private static int RunSweep(Dictionary<string, string> opts)
        {
            string dataDir = GetOpt(opts, "data-dir", Path.Combine("..", "SCALPING", "data"));
            var data = CsvBarLoader.LoadFromDirectory(dataDir);
            var costs = SimulationCostModel.FtmoDefault;

            DateTime fullStart = new DateTime(2025, 10, 20, 0, 0, 0, DateTimeKind.Utc);
            DateTime fullEnd = new DateTime(2026, 11, 21, 0, 0, 0, DateTimeKind.Utc);
            DateTime splitUtc = new DateTime(2026, 7, 24, 0, 0, 0, DateTimeKind.Utc);

            Console.WriteLine("=== S&D DAY-SCALPING PARAMETER CALIBRATION SWEEP (IS vs OOS vs STRESS) ===");

            var candidates = new List<(string Name, Action<BacktestConfig> Mutate)>
            {
                ("V2_Base_075_100", c => {
                    c.Params.EnableTier2M5Zones = false; c.Params.SessionStartHourVn = 10; c.Params.SessionEndHourVn = 17;
                    c.Params.MinSlPrice = 4.0; c.Params.AllowTwoBarDisplacement = false; c.Params.RequireBothFvgAndBos = true;
                    c.Params.EnableFvgRetestTrigger = false; c.Params.PartialClosePercent = 0.0; c.Params.BreakevenTriggerRR = 1.5; c.Params.TrailingTriggerRR = 1.8; c.Params.TargetRR = 5.0;
                    c.Params.RiskPercent = 0.75; c.Params.EnableProfitCushionScaling = true; c.Params.ProfitCushionThresholdPercent = 2.0; c.Params.CushionRiskPercent = 1.00;
                    c.Params.DailyProfitTargetPercent = 3.5; c.Params.DailyHardProfitCapPercent = 4.5; c.Params.MaxDailyLossPercent = 3.0;
                }),
                ("V2_Base_075_125", c => {
                    c.Params.EnableTier2M5Zones = false; c.Params.SessionStartHourVn = 10; c.Params.SessionEndHourVn = 17;
                    c.Params.MinSlPrice = 4.0; c.Params.AllowTwoBarDisplacement = false; c.Params.RequireBothFvgAndBos = true;
                    c.Params.EnableFvgRetestTrigger = false; c.Params.PartialClosePercent = 0.0; c.Params.BreakevenTriggerRR = 1.5; c.Params.TrailingTriggerRR = 1.8; c.Params.TargetRR = 5.0;
                    c.Params.RiskPercent = 0.75; c.Params.EnableProfitCushionScaling = true; c.Params.ProfitCushionThresholdPercent = 2.0; c.Params.CushionRiskPercent = 1.25;
                    c.Params.DailyProfitTargetPercent = 4.0; c.Params.DailyHardProfitCapPercent = 5.0; c.Params.MaxDailyLossPercent = 3.0;
                }),
                ("V2_Brk_050_100", c => {
                    c.Params.EnableTier2M5Zones = false; c.Params.SessionStartHourVn = 10; c.Params.SessionEndHourVn = 17;
                    c.Params.MinSlPrice = 4.0; c.Params.AllowTwoBarDisplacement = false; c.Params.RequireBothFvgAndBos = true;
                    c.Params.EnableFvgRetestTrigger = false; c.Params.PartialClosePercent = 0.0; c.Params.BreakevenTriggerRR = 1.5; c.Params.TrailingTriggerRR = 1.8; c.Params.TargetRR = 5.0;
                    c.Params.EnableBreakerFlipZones = true;
                    c.Params.RiskPercent = 0.50; c.Params.EnableProfitCushionScaling = true; c.Params.ProfitCushionThresholdPercent = 1.5; c.Params.CushionRiskPercent = 1.00;
                    c.Params.DailyProfitTargetPercent = 3.5; c.Params.DailyHardProfitCapPercent = 4.5; c.Params.MaxDailyLossPercent = 2.5;
                }),
                ("V2_Brk_075_100", c => {
                    c.Params.EnableTier2M5Zones = false; c.Params.SessionStartHourVn = 10; c.Params.SessionEndHourVn = 17;
                    c.Params.MinSlPrice = 4.0; c.Params.AllowTwoBarDisplacement = false; c.Params.RequireBothFvgAndBos = true;
                    c.Params.EnableFvgRetestTrigger = false; c.Params.PartialClosePercent = 0.0; c.Params.BreakevenTriggerRR = 1.5; c.Params.TrailingTriggerRR = 1.8; c.Params.TargetRR = 5.0;
                    c.Params.EnableBreakerFlipZones = true;
                    c.Params.RiskPercent = 0.75; c.Params.EnableProfitCushionScaling = true; c.Params.ProfitCushionThresholdPercent = 2.0; c.Params.CushionRiskPercent = 1.00;
                    c.Params.DailyProfitTargetPercent = 3.5; c.Params.DailyHardProfitCapPercent = 4.5; c.Params.MaxDailyLossPercent = 3.0;
                }),
            };

            foreach (var (name, mutate) in candidates)
            {
                var cfg = new BacktestConfig();
                mutate(cfg);
                PrintSweepLine(name, data, cfg, fullStart, splitUtc, fullEnd, costs);
            }

            return 0;
        }

        private static void PrintSweepLine(
            string name,
            MarketDataSet data,
            BacktestConfig cfg,
            DateTime fullStart,
            DateTime splitUtc,
            DateTime fullEnd,
            SimulationCostModel costs)
        {
            var full = BacktestEngine.Run(data, cfg, fullStart, fullEnd, costs, name);
            var isRes = BacktestEngine.Run(data, cfg, fullStart, splitUtc, costs, name + "_IS");
            var oosRes = BacktestEngine.Run(data, cfg, splitUtc, fullEnd, costs, name + "_OOS");
            var stressRes = BacktestEngine.Run(data, cfg, fullStart, fullEnd, SimulationCostModel.FtmoStress, name + "_STRESS");

            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "{0,-18} | FULL: T={1,3} WR={2,4:F1}% PF={3,4:F2} Net={4,8:+$#,##0;-$#,##0;$0} ({5:+0.0;-0.0;0.0}%) R={6:+0.0;-0.0;0.0} DD={7,4:F2}% Day={8,4:F2}% | 30D: Best={9:+0.0;-0.0;0.0}% S1={10} | IS={11:F2} OOS={12:F2} STR={13:F2} ({14:+0.0;-0.0;0.0}%)",
                name, full.TotalTrades, full.WinRatePercent, full.ProfitFactor, full.NetProfit, full.RoiPercent, full.TotalNetR,
                full.MaxPeakToTroughEquityDrawdownPercent, full.MaxDailyEquityDrawdownPercent,
                full.Best30DayRoiPercent, full.Step1PassWindows,
                isRes.ProfitFactor, oosRes.ProfitFactor,
                stressRes.ProfitFactor, stressRes.RoiPercent));
        }

        private static int RunSingle(Dictionary<string, string> opts)
        {
            string dataDir = GetOpt(opts, "data-dir", Path.Combine("..", "SCALPING", "data"));
            string presetPath = opts.TryGetValue("preset", out string p) ? p : null;
            DateTime from = DateTime.Parse(GetOpt(opts, "from", "2025-10-20"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            DateTime to = DateTime.Parse(GetOpt(opts, "to", "2026-11-21"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);

            var data = CsvBarLoader.LoadFromDirectory(dataDir);
            var cfg = string.IsNullOrWhiteSpace(presetPath) ? new BacktestConfig() : PresetLoader.LoadCbotset(presetPath);
            string label = string.IsNullOrWhiteSpace(presetPath) ? "Default" : Path.GetFileNameWithoutExtension(presetPath);
            var res = BacktestEngine.Run(data, cfg, from, to, SimulationCostModel.FtmoDefault, label);
            Console.WriteLine(ReportFormatter.FormatSummary(res));
            Console.WriteLine(ReportFormatter.FormatBreakdowns(res));
            return 0;
        }

        private static Dictionary<string, string> ParseOptions(string[] args, int startIdx)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = startIdx; i < args.Length; i++)
            {
                if (!args[i].StartsWith("--", StringComparison.Ordinal))
                    continue;
                string key = args[i].Substring(2);
                string val = (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    ? args[++i]
                    : "true";
                dict[key] = val;
            }
            return dict;
        }

        private static string GetOpt(Dictionary<string, string> opts, string key, string fallback) =>
            opts.TryGetValue(key, out string v) ? v : fallback;

        private static int PrintUnknown(string cmd)
        {
            Console.Error.WriteLine("Unknown command: " + cmd);
            PrintUsage();
            return 1;
        }

        private static void PrintUsage()
        {
            Console.WriteLine("Usage:");
            Console.WriteLine("  evaluate --data-dir ../SCALPING/data [--presets-dir presets]");
            Console.WriteLine("  sweep    --data-dir ../SCALPING/data");
            Console.WriteLine("  run      --data-dir ../SCALPING/data [--preset presets/v1.0_ftmo_flagship_hybrid.cbotset --from 2025-10-20 --to 2026-11-21]");
        }
    }
}
