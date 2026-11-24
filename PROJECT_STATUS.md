# Project Status & Roadmap — `SuppliesnDemandsScalping` v2.0.0

**Date:** 2026-11-24  
**Objective:** Deliver a production-ready, cTrader Cloud-compatible **XAUUSD (`M5` trigger + `M15` S&D & Breaker Zones + `H1` Bias)** Supply & Demand day-scalping cBot engineered to pass the **FTMO 2-Step Challenge** within 30 days.  
**Dataset:** Read-only FTMO `XAUUSD` historical bars (`../SCALPING/data`, `2025-10-20` to `2026-11-20`, 13 months / ~280 trading days).

---

## Backtest Performance Summary — `v2.0.0` (13-Month & 30-Day Rolling Step-1/Step-2)

| Preset | Risk Model | 13M ROI | Trades | WR | PF (Full / IS / OOS / Stress) | Best 30D | Step 1 (`+10%`) / Step 2 (`+5%`) | Peak DD / Max Daily | FTMO Breaches |
| :--- | :---: | ---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **`v2.0_ftmo_step1_fastpass`** *(Step-1 Fast-Pass)* | `0.75% -> 1.25%` | **`+17.07%`** (`+$17,075`) | 42 | 47.6% | **1.99** / 1.49 / 2.38 / **1.65** (`+10.8%`) | **`+11.43%`** | **`6` / `37`** (of `368`) | **5.26%** / **1.33%** | 0 / 0 |
| **`v2.0_ftmo_breaker_cushion`** *(Breaker + Cushion)* | `0.50% -> 1.00%` | **`+13.88%`** (`+$13,877`) | 60 | 46.7% | **1.64** / 1.40 / 1.68 / **1.27** (`+6.2%`) | **`+10.10%`** | **`3` / `—`** | **5.29%** / **1.75%** | 0 / 0 |
| **`v1.1_ftmo_challenge_075`** *(Flat 0.75%)* | `0.75%` | **`+12.77%`** (`+$12,772`) | 42 | 47.6% | **1.94** / 1.58 / 3.22 / **1.71** (`+8.9%`) | `+9.9%` | — | **4.78%** / **0.80%** | 0 / 0 |
| **`v1.0_ftmo_m15_runner`** *(Flat 0.50%)* | `0.50%` | **`+8.35%`** (`+$8,351`) | 42 | 47.6% | **1.93** / 1.58 / 3.22 / **1.71** (`+5.9%`) | `+6.0%` | — | **3.22%** / **0.53%** | 0 / 0 |
| **`v1.0_ftmo_flagship_m15`** *(Ultra-Low DD 0.25%)* | `0.25%` | **`+4.09%`** (`+$4,085`) | 42 | 47.6% | **1.93** / 1.58 / 3.26 / **1.71** (`+2.9%`) | `+3.0%` | — | **1.62%** / **0.27%** | 0 / 0 |

---

## Checklists

### Build & Verification
- [x] Implement `v2.0.0` 4-Pillar extensions in single-file `SuppliesnDemandsScalping.cs` (`AccessRights.None`, `80` parameters).
- [x] Run `dotnet build SuppliesnDemandsScalping.sln -c Release -p:AlgoPublish=false` (`0` warnings, `0` errors).
- [x] Run `dotnet test SuppliesnDemandsScalping.Tests/SuppliesnDemandsScalping.Tests.csproj -c Release` (**`11 / 11` passed**, `0` warnings).
- [x] Run `python3 deployment/install.py` and verify `80`-parameter metadata parity across all `6` presets + SHA-256 (`79df4cba...`, `instanceStarted: false`).

---

## Phase 3 Research — Inverse Historical Candle Discovery (`2026-11-24`)

To solve `v2.0.0`'s low trade cadence (`42` trades / `13M` -> `1.6%` 30-day Step-1 pass rate), an isolated `.NET 8.0` candle-mining study ([`INVERSE_CANDLE_DISCOVERY.md`](INVERSE_CANDLE_DISCOVERY.md)) was conducted across locked `Discovery` (`2025-11-21..2026-06-10`), `Validation` (`2026-06-10..2026-09-01`), and `Untouched Holdout` (`2026-09-01..2026-11-20`) splits:

- **Phase 1 (`M5 AsiaOpen`, `00:00–01:55 UTC`):** `446` trades in `12M`, `PF 1.18`, `+84.1%` ROI, `115/239 (48.1%)` independent 30D Step-1 passes (`0/0` breaches), but compressed to `PF 1.02` under `FtmoStress` and `PF 0.93` on Holdout.
- **Phase 2 (`M15 ShanghaiBox + M15Squeeze` Ensemble):** `406–418` trades in `12M`, **`PF 1.29–1.36` (`FtmoDefault`) / `PF 1.16–1.17` (`FtmoStress`)**, **`+121.4%` ROI** at `0.75%->1.15%`, **`100/239 (41.8%)`** independent 30D Step-1 passes (`47.7%` in 1,000-run Monte Carlo), and **`0/0` breaches** at `0.50%` flat across all `263` windows (`54.0%` Step-2).
- **Portfolio Synergy:** `v2.0.0` (`+$7,409` / `+5.25R` across Aug–Nov 2026) directly hedged Phase 2's Q4 breakout drawdown. Recommended architecture: deploy `ShanghaiBox + M15Squeeze` as a **separate standalone cBot** alongside `SuppliesnDemandsScalping v2.0.0` with an account-wide FTMO equity guard.
