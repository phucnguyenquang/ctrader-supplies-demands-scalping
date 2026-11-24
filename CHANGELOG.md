# Changelog

## [2.0.1-docs] - 2026-11-24

### Added / Updated
- Added [`INVERSE_CANDLE_DISCOVERY.md`](INVERSE_CANDLE_DISCOVERY.md) documenting the quantitative `XAUUSD` candle-mining study (`ShanghaiBox + M15Squeeze` ensemble, `41.8%–48.1%` 30-day Step-1 pass rate vs. `1.6%` in `v2.0.0`, `FtmoStress` resilience, and Q4 portfolio synergy).
- Synchronized [`README.md`](README.md), [`STRATEGY.md`](STRATEGY.md), [`PROJECT_STATUS.md`](PROJECT_STATUS.md), and [`AGENTS.md`](AGENTS.md) with the shipped `v2.0.0` (`80`-parameter) architecture and Phase 3 research roadmap. No C# or `.algo` binary changes.

## [2.0.0] - 2026-11-23

### Added
- **4-Pillar FTMO Step-1 Fast-Pass Architecture (`80` parameters):**
  - **Setup B — S&D Breaker / Flip Zones (`EnableBreakerFlipZones`):** Flips impulsively broken `M15` Supply/Demand zones into opposite-side Breaker zones (`+18` trades, `PF 1.64` with Profit-Cushion Scaling, `OOS PF 1.68`, `STRESS PF 1.27`).
  - **Setup C — Base Compression Breakout (`EnableBaseBreakoutSetup`):** Optional tight-base compression -> displacement breakout trigger.
  - **Dynamic Profit-Cushion Risk Scaling (`EnableProfitCushionScaling`):** Scales risk only after building a profit cushion above `StartingAccountBalance`, automatically dropping back to base risk if equity dips (`v2.0_ftmo_step1_fastpass.cbotset`: **`+17.07%`** 13M ROI, **`PF 1.99`**, **`Best 30D = +11.43%`**, **`6` rolling 30-day Step-1 passes**, **`37` Step-2 passes**, `0` FTMO breaches).
  - **BE Pyramid Add-On (`EnableBreakevenPyramidAddon`) & Smart `19:00 VN` Runner (`EnableSmartSessionEndRunner`):** Configurable risk-free add-on and `+0.50R`-locked runner mode through `22:00 VN`.
- **30-Day Rolling Challenge Evaluator (`BacktestEngine` & `ReportFormatter`):** Computes rolling 30-day ROI, Step 1 (`+10%`), and Step 2 (`+5%`) pass counts.
- **Expanded Unit Tests (`11 / 11` passing):** Added tests for Profit-Cushion Scaling, Breaker Flip Zones, and `22:00 VN` Smart Runner hard close.

## [1.1.0] - 2026-11-23
- Uncapped `5.0R` runner + delayed BE (`1.5R`) + closed-bar trailing (`1.8R`) lifting `0.25%`-risk PF from `1.64` to `1.93` (`+4.1%` ROI, `1.62%` DD).

## [1.0.0] - 2026-11-23
- Initial single-file production cBot, xUnit test suite, 13-month calibrated backtester, `.cbotset` presets, and `deployment/install.py`.
