# Repository Guidelines

## Project Structure
- [`SuppliesnDemandsScalping/SuppliesnDemandsScalping.cs`](SuppliesnDemandsScalping/SuppliesnDemandsScalping.cs) — Single-file production cBot (`namespace cAlgo.Robots`, `AccessRights.None`, `TimeZones.UTC`, zero external HTTP/WebSocket/file/UI calls). All runtime host logic, chart visuals/HUD, and pure deterministic strategy code (`SndScalpingStrategyCore`) must remain inside this single file so users can deploy directly to cTrader Cloud and Desktop without multi-file dependencies.
- [`SuppliesnDemandsScalping.Tests/`](SuppliesnDemandsScalping.Tests/) — Deterministic xUnit unit test project compiling `SuppliesnDemandsScalping.cs` directly (`AlgoBuild=false`, `AlgoPublish=false`).
- [`SuppliesnDemandsScalping.Backtester/`](SuppliesnDemandsScalping.Backtester/) — Standalone calibrated `.NET 6.0` (`RollForward=Major`, `AlgoBuild=false`) local CLI backtester evaluating `SndScalpingStrategyCore` over the read-only FTMO MCP historical CSV dataset (`../SCALPING/data`, `2025-10-20` to `2026-11-20`, `H1`, `M15`, `M5`, `M1` sub-bars + `manifest.json` cost models).
- [`presets/`](presets/) — JSON `.cbotset` configurations aligned 1:1 with compiled `.algo.metadata` property names.
- [`deployment/install.py`](deployment/install.py) — Only authorized mechanism for installing `.algo` and editable source into `~/cAlgo/Sources/Robots/` (SHA-256 verified, `instanceStarted: false`).
- [`INVERSE_CANDLE_DISCOVERY.md`](INVERSE_CANDLE_DISCOVERY.md) — Quantitative `XAUUSD` candle-mining & FTMO 30-day Step-1 discovery report.

## Build, Test & Backtest Commands
Run from `SuppliesnDemandsScalping/` (always pass `-p:AlgoPublish=false` on manual cBot builds):

```sh
dotnet build SuppliesnDemandsScalping.sln -c Release -p:AlgoPublish=false
dotnet test SuppliesnDemandsScalping.Tests/SuppliesnDemandsScalping.Tests.csproj -c Release
dotnet run --project SuppliesnDemandsScalping.Backtester -c Release -- evaluate --data-dir "../SCALPING/data"
python3 deployment/install.py
```

## Coding & Verification Standards
- Preserve `[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None, DefaultSymbolName = "XAUUSD", DefaultTimeFrame = "M5")]`.
- Keep pure deterministic logic in `SndScalpingStrategyCore` and keep all unit tests deterministic without network or workstation-clock dependencies.
- **Closed-Bar Causality:** Resolve the strictly closed primary bar offset dynamically (`ResolveLastClosedBarOffset` checking `Bars.OpenTimes.Last(0) + primaryDuration <= Server.Time` for cTrader `5.9.x` compatibility) and align higher-timeframe (`M15`, `H1`) lookups strictly by closed-bar completion timestamp (`closedBarOpenUtc + primaryDuration`). Never evaluate forming bars.
- **Backtester Parity:** Evaluate broker stop-loss fills (`TryFillBrokerStopLoss`) *before* excursion/kill-switch checks in intrabar tick simulation so synthetic wicks beyond SL do not trigger false `KillSwitch` exits.
- **Chart Visuals Ownership:** Use deterministic, instance-scoped object names for Supply/Demand rectangles, entry/SL/TP markers, and the live FTMO HUD panel, with a toggle (`EnableChartVisuals = false`) for fast backtesting/optimization.
- Require `0` compiler warnings and `0` errors across Release builds and tests.
- Never start a live or demo cTrader instance automatically during installation.
- Update [`PROJECT_STATUS.md`](PROJECT_STATUS.md), [`CHANGELOG.md`](CHANGELOG.md), and [`deployment/DEPLOYMENT.md`](deployment/DEPLOYMENT.md) whenever strategy rules, presets, or installed builds change.
