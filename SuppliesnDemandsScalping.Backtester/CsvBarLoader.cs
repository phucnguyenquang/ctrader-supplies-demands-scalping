using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using cAlgo.Robots;

namespace cAlgo.Backtesting
{
    public static class CsvBarLoader
    {
        public static MarketDataSet LoadFromDirectory(string dataDir)
        {
            if (string.IsNullOrWhiteSpace(dataDir) || !Directory.Exists(dataDir))
                throw new DirectoryNotFoundException("Data directory not found: " + dataDir);

            string h1Path = Path.Combine(dataDir, "ftmo_xauusd_h1.csv");
            string m15Path = Path.Combine(dataDir, "ftmo_xauusd_m15.csv");
            string m5Path = Path.Combine(dataDir, "ftmo_xauusd_m5.csv");
            string m1Path = Path.Combine(dataDir, "ftmo_xauusd_m1.csv");

            if (!File.Exists(h1Path)) throw new FileNotFoundException("Required H1 CSV missing", h1Path);
            if (!File.Exists(m15Path)) throw new FileNotFoundException("Required M15 CSV missing", m15Path);
            if (!File.Exists(m5Path)) throw new FileNotFoundException("Required M5 CSV missing", m5Path);

            return new MarketDataSet
            {
                H1Bars = LoadCsv(h1Path),
                M15Bars = LoadCsv(m15Path),
                M5Bars = LoadCsv(m5Path),
                M1Bars = File.Exists(m1Path) ? LoadCsv(m1Path) : Array.Empty<BarSnapshot>()
            };
        }

        public static BarSnapshot[] LoadCsv(string path)
        {
            var bars = new List<BarSnapshot>();
            DateTime? prev = null;

            using var reader = new StreamReader(path);
            string header = reader.ReadLine();
            if (header == null)
                return Array.Empty<BarSnapshot>();

            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                string[] parts = line.Split(',');
                if (parts.Length < 5)
                    throw new InvalidDataException($"Invalid CSV row in {path}: {line}");

                DateTime ts = DateTime.Parse(
                    parts[0],
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
                ts = DateTime.SpecifyKind(ts, DateTimeKind.Utc);

                if (prev.HasValue && ts <= prev.Value)
                    throw new InvalidDataException($"Non-ascending timestamp in {path}: {prev.Value:O} -> {ts:O}");
                prev = ts;

                double open = double.Parse(parts[1], CultureInfo.InvariantCulture);
                double high = double.Parse(parts[2], CultureInfo.InvariantCulture);
                double low = double.Parse(parts[3], CultureInfo.InvariantCulture);
                double close = double.Parse(parts[4], CultureInfo.InvariantCulture);
                double vol = parts.Length >= 6 ? double.Parse(parts[5], CultureInfo.InvariantCulture) : 0.0;

                bars.Add(new BarSnapshot
                {
                    OpenTimeUtc = ts,
                    Open = open,
                    High = high,
                    Low = low,
                    Close = close,
                    TickVolume = vol
                });
            }

            return bars.ToArray();
        }
    }
}
