# XAUUSD Supply & Demand Day-Scalping cBot (`v2.0.0`, FTMO 2-Step)

Production single-file **cTrader Automate** cBot targeting **cTrader Cloud** and **cTrader Desktop** execution on **XAUUSD (`M5` chart with `M15` & `H1` multi-timeframe analysis)**. Engineered specifically for the **FTMO 2-Step Challenge** with `80` configurable parameters, dynamic Profit-Cushion Risk Scaling, M15 S&D + Breaker/Flip Zones, `5.0R` fat-tail runners, dual-clock FTMO daily protection, and an on-chart Supply & Demand + FTMO HUD overlay.

---

## Project Structure

- [`SuppliesnDemandsScalping/SuppliesnDemandsScalping.cs`](SuppliesnDemandsScalping/SuppliesnDemandsScalping.cs) — Single-file production cBot (`AccessRights = AccessRights.None`, `TimeZones.UTC`, zero external HTTP/WebSocket/file/UI calls) housing both the cTrader `Robot` host (with chart visuals/HUD) and `SndScalpingStrategyCore`.
- [`SuppliesnDemandsScalping.Tests/`](SuppliesnDemandsScalping.Tests/) — Deterministic xUnit test suite (`11 / 11` passing) exercising zone detection, Breaker flips, `M5` confirmation triggers, `UTC+7` session boundaries, Profit-Cushion sizing, daily profit cap/circuit breakers, and backtester simulation parity.
- [`SuppliesnDemandsScalping.Backtester/`](SuppliesnDemandsScalping.Backtester/) — Standalone calibrated `.NET 6.0` CLI executing `SndScalpingStrategyCore` on read-only FTMO MCP historical CSV bars (`../SCALPING/data`) across `FULL` (13M), `IS` (70%), `OOS` (30%), `STRESS` (`$0.65` spread + `$0.25` adverse slippage/fill), and rolling 30-day Step-1/Step-2 windows.
- [`presets/`](presets/) — `6` `.cbotset` configurations aligned 1:1 with the `80` `.algo.metadata` property names.
- [`deployment/`](deployment/) — Automated metadata/preset validator (`install.py`), SHA-256 verified `.algo` package, and [`deployment/DEPLOYMENT.md`](deployment/DEPLOYMENT.md).
- [`STRATEGY.md`](STRATEGY.md) — Formal mathematical specification, `v2.0.0` 4-Pillar extensions, M5 triggers, and FTMO risk architecture.
- [`INVERSE_CANDLE_DISCOVERY.md`](INVERSE_CANDLE_DISCOVERY.md) — 2026-11-24 quantitative candle-mining study (`ShanghaiBox + M15Squeeze`) analyzing 30-day Step-1 pass rates (`41.8%–48.1%`) vs. `v2.0.0` (`1.6%`).
- [`PROJECT_STATUS.md`](PROJECT_STATUS.md) — Performance tables, verification checklists, and Phase 3 research roadmap.
- [`AGENTS.md`](AGENTS.md) — Repository engineering, causality, and verification standards.
- [`CHANGELOG.md`](CHANGELOG.md) — Versioned change history.

---

## Strategy Overview (`v2.0.0`)

1. **Trading Window (`10:00 – 17:00 UTC+7` in `v2.0` / `09:00 – 19:00 UTC+7` in `v1.0`):** Causal closed-bar evaluation with optional Smart Session-End Runner (`EnableSmartSessionEndRunner`, locking `+0.50R` at `19:00 VN` and hard-closing at `22:00 VN`).
2. **Multi-Timeframe S&D + Breaker Engine:**
   - **H1:** Causal directional bias (`EMA50` + swing structure).
   - **Tier 1 (`M15`):** Primary Supply & Demand zones (`1–4` compact base candles, `>= 1.3x ATR` explosive departure, 3-candle FVG imbalance, and BOS).
   - **Setup B (`EnableBreakerFlipZones`):** Flips impulsively broken `M15` S&D zones into opposite-side Breaker zones.
   - **Setup C (`EnableBaseBreakoutSetup`):** Optional tight-base compression -> displacement breakout trigger.
3. **M5 Confirmation Trigger:** Enters on closed `M5` Rejection/Engulfing or `M5` Micro-CHOCH inside fresh, unmitigated zones.
4. **Fat-Tail Runner & Profit-Cushion Scaling (`v2.0_ftmo_step1_fastpass`):**
   - `0.75%` base risk scaling to `1.25%` only after building a `+2.0%` profit cushion (auto-reverting on drawdown).
   - `Breakeven @ +1.5R`, closed-bar trailing `@ +1.8R`, `TargetRR = 5.0R` (`PF 1.99`, `OOS PF 2.38`, `STRESS PF 1.65`, `0` FTMO breaches).

---

## Presets (`presets/`)

| Preset | Risk Model | 13M ROI | PF (`Full` / `Stress`) | Best 30D | Use Case |
| :--- | :---: | ---: | :---: | ---: | :--- |
| [`v2.0_ftmo_step1_fastpass.cbotset`](presets/v2.0_ftmo_step1_fastpass.cbotset) | `0.75% -> 1.25%` | **`+17.07%`** | **1.99** / **1.65** | **`+11.43%`** | Step-1 Fast-Pass (`6` rolling S1 passes) |
| [`v2.0_ftmo_breaker_cushion.cbotset`](presets/v2.0_ftmo_breaker_cushion.cbotset) | `0.50% -> 1.00%` | **`+13.88%`** | **1.64** / **1.27** | **`+10.10%`** | Higher-cadence Breaker + Cushion (`60` trades) |
| [`v1.1_ftmo_challenge_075.cbotset`](presets/v1.1_ftmo_challenge_075.cbotset) | `0.75%` flat | `+12.77%` | **1.94** / **1.71** | `+9.9%` | Flat-risk Step-1/Step-2 |
| [`v1.0_ftmo_m15_runner.cbotset`](presets/v1.0_ftmo_m15_runner.cbotset) | `0.50%` flat | `+8.35%` | **1.93** / **1.71** | `+6.0%` | Balanced Step-2 / Funded |
| [`v1.0_ftmo_flagship_m15.cbotset`](presets/v1.0_ftmo_flagship_m15.cbotset) | `0.25%` flat | `+4.09%` | **1.93** / **1.71** | `+3.0%` | Ultra-low DD Funded (`1.62%` Peak DD) |
| [`v1.0_ftmo_10_19_vn.cbotset`](presets/v1.0_ftmo_10_19_vn.cbotset) | `0.50%` flat | — | — | — | Extended `10:00–19:00 VN` window |

---

## Build, Test & Backtest Commands

Run all commands from the `SuppliesnDemandsScalping/` repository root:

```sh
dotnet build SuppliesnDemandsScalping.sln -c Release -p:AlgoPublish=false
dotnet test SuppliesnDemandsScalping.Tests/SuppliesnDemandsScalping.Tests.csproj -c Release
dotnet run --project SuppliesnDemandsScalping.Backtester -c Release -- evaluate --data-dir "../SCALPING/data"
python3 deployment/install.py
```
