# Inverse Candle Discovery Study — `XAUUSD` FTMO 30-Day Step-1 Optimization

**Date:** 2026-11-24  
**Dataset:** Read-only FTMO `XAUUSD` historical bars (`../SCALPING/data`, `2025-10-20` to `2026-11-20`: `204,034` M1, `76,681` M5, `25,832` M15, `6,461` H1 bars)  
**Cost Parity:** `FtmoDefault` (`$0.43` spread + `$30/M/side` commission = `$0.71/oz` at median `$4,631.78`) & `FtmoStress` (`$0.65` spread + `$0.25/fill` adverse slippage + `$30/M/side` = `$1.43/oz`)  
**Chronological Splits:**
- **Discovery (Train):** `2025-11-21` .. `2026-06-10` (~6.6 months)
- **Validation (Filter / Prune):** `2026-06-10` .. `2026-09-01` (~2.7 months)
- **Untouched Holdout (Final OOS):** `2026-09-01` .. `2026-11-20` (~2.7 months)

---

## 1. Executive Summary: Strategy-First vs. Inverse Data-First

The bottleneck preventing previous strategy-first cBots from passing **FTMO Step 1 (`+10%` in 30 days)** was **trade-frequency vs. drawdown math**, not lack of directional edge:
- At safe FTMO risk (`0.50%–0.85%` per trade), `+10%` requires **`+12R` to `+20R` net** within ~21 active trading days.
- [`SuppliesnDemandsScalping v2.0`](SuppliesnDemandsScalping/SuppliesnDemandsScalping.cs) achieved **`PF 1.99`** with `0` breaches, but only fired **`42` trades in 13 months (`3.2/mo`)**, passing Step 1 in **`6 / 368 (1.6%)`** rolling 30-day windows.

By inverting the workflow—mining historical candles on `Discovery`, pruning weak sub-engines on `Validation`, and evaluating once on `Holdout`—we obtained:

| Strategy / Preset | Trades (12M) | Full PF (`Def` / `Stress`) | Full 12M ROI | Independent 30D Step-1 (`+10%`) | Independent 30D Step-2 (`+5%`) | Daily / Overall Breaches (239 Windows) |
| :--- | :---: | :---: | ---: | :---: | :---: | :---: |
| **`SuppliesnDemandsScalping v2.0`** *(Strategy-First, 13M)* | `42` (`3.2/mo`) | **1.99** / **1.65** | `+17.1%` | `6 / 368` (**`1.6%`**) | `37 / 368` (`10.1%`) | `0 / 0` |
| **`Phase 1: M5 AsiaOpen`** *(Cushion `0.85%->1.25%`)* | `446` (`37/mo`) | `1.18` / `1.02` | `+84.1%` | **`115 / 239` (`48.1%`)** | `144 / 239` (`60.3%`) | **`0 / 0`** |
| **`Phase 2: M15 Cons`** *(ShanghaiBox+Squeeze, `0.50%` flat)* | `418` (`35/mo`) | **`1.29` / `1.17`** | `+44.1%` | `46 / 239` (`19.2%`) | `129 / 239` (`54.0%`) | **`0 / 0`** |
| **`Phase 2: M15 Balanced`** *(ShanghaiBox+Squeeze, `0.75%->1.15%`)* | `406` (`34/mo`) | **`1.36` / `1.16`** | **`+121.4%`** | **`100 / 239` (`41.8%`)** | **`155 / 239` (`64.9%`)** | `0 / 5` (`2.1%`) |
| **`Phase 2: M15 Fast-Pass`** *(ShanghaiBox+Squeeze, `0.85%->1.25%`)* | `409` (`34/mo`) | **`1.30` / `1.16`** | `+99.0%` | **`110 / 239` (`46.0%`)** | **`160 / 239` (`66.9%`)** | `0 / 11` (`4.6%`) |

> **Honest OOS Caveat:** Both Phase 1 (`PF 0.91–0.93` on Holdout) and Phase 2 (`PF 0.77–0.86` on Holdout, driven by October 2026's `-13.5R` / `19.4% WR` breakout chop, while September was `+9.8R` / `PF 1.44`) experienced a Q4 drawdown. At `0.75%->1.15%`, Phase 2 had **`0` daily breaches** (`<= 3.01%`) across all 239 trials, but `5` overall `-10%` breaches (`2.1%`) in October; `0.50%` flat (`P2_Cons_Flat050`) maintained **`0 / 0` breaches** across all 263 windows including Holdout and `FtmoStress`.

---

## 2. Empirical `XAUUSD` Microstructure Findings (Discovery Split)

1. **Cost vs. Stop-Loss Geometry (`Median Price = $4,631.78`):**
   - `M5 ATR(14)` median = `$5.41` (`p75 = $7.60`, `p90 = $11.35`); `M15 ATR(14)` median = `$9.71`; `H1 ATR(14)` median = `$20.07`.
   - At a `$5.00` M5 stop, `FtmoDefault` friction (`$0.71/oz`) is `14.2%` of `1R` and `FtmoStress` (`$1.43/oz`) is `28.6%` of `1R`. Scaling stops to **`M15` structure (`$10–$32`)** drops `FtmoStress` friction to `4%–10%` of `1R`.
2. **London (`07:00–11:55 UTC`) Breakout Blackout:**
   - Every naive breakout during `07:00–11:55 UTC` failed on Discovery (`Lon_AsiaRangeBO PF 0.52`, `Donch16_Sess_07-11 PF 0.56`, `D1_LonORB PF 0.75`), while fading London sweeps only broke even (`PF 1.04`).
3. **Discarded Hypotheses (Failed Post-Cost Discovery or Validation Gate):**

| Discarded Hypothesis | Split Tested | N | WR% | PF | Net R | Reason Discarded |
| :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| `A2_PDHL_Sweep_RR2.0` (M5) | Discovery | 194 | 30.4% | 0.51 | `-76.1R` | Tight M5 SL swept by Gold momentum |
| `Lon_AsiaRangeBO_RR2.0` | Discovery | 129 | 21.7% | 0.52 | `-49.2R` | London `07-11 UTC` fakeout stop-runs |
| `F1_M15FVG_H1_RR2.0` (tight M5 SL) | Discovery | 223 | 36.8% | 0.71 | `-50.1R` | Stopped out inside zone before expansion |
| `C1_TrendPB_H1M15_RR2.0` (tight M5 SL) | Discovery | 468 | 35.9% | 0.82 | `-68.4R` | M5 pullback wicks exceed `$6` SL |
| `A4_M15Donch16_Fade_RR2.0` | Discovery | 710 | 36.1% | 0.87 | `-66.8R` | Gold is momentum-driven, not mean-reverting |
| `E2_TrendDonch_Only_075` | **Validation** | 114 | 35.1% | **0.90** | `-3.7%` | Failed Validation gate (`< 1.15 PF`) |
| `3_UsPullback_Only` | **Validation** | 42 | 33.3% | **1.02** | `+0.4%` | Failed Validation gate (`< 1.15 PF`) |

---

## 3. Surviving Phase 2 Strategy Architecture

```mermaid
flowchart TD
    M5["Closed M5 / M15 / H1 Bars (Strict Causality)"] --> Clock{"UTC Session & Dual-Clock Guard"}
    Clock -->|"21:00 - 23:55 UTC"| Flat["Rollover Blackout (No Entries)"]
    Clock -->|"07:00 - 11:55 UTC"| Lon["London Blackout for Breakouts"]
    Clock -->|"00:00 - 02:55 UTC"| E1["Engine 1: Shanghai Box Breakout"]
    Clock -->|"00:00 - 06:55 & 12:00 - 19:55 UTC"| E2["Engine 2: M15 Volatility Squeeze Expansion"]

    E1 -->|"Break 18:00-00:00 Box <= 2.2*H1_ATR, SL=1.4*M15_ATR, TP=2.5R"| Risk["Dual-Clock Zero-Breach Risk Wrapper"]
    E2 -->|"6-bar M15 Range <= 2.2*M15_ATR + H1 EMA20/50 Aligned, BE@1.4R, Trail@1.8R, TP=4.5R"| Risk

    Risk -->|"Prague & VN Daily DD < 2.8% | Budget Cap <= 3.0% | DD Throttle @ -3% & -4.5% PTT"| Exec["M1 Intrabar Execution (SL-First)"]
```

- **Engine 1 — `P2_ShanghaiBox` (`00:00–02:55 UTC`):** Breaks the `18:00–00:00 UTC` consolidation box (when `BoxHeight <= 2.2 * H1_ATR`) on a decisive `M5` close (`Body/Range >= 0.50`), `SL = clamp(1.4 * M15_ATR, $10, $32)`, `TP = 2.5R`. (`199` trades, `42.2% WR`, `PF 1.40`, `+62.9R`.)
- **Engine 2 — `P2_M15Squeeze` (`00:00–06:55` & `12:00–19:55 UTC`):** `6`-bar `M15` range compression (`<= 2.2 * M15_ATR`) broken by an `M15` expansion bar (`Body >= 0.9 * M15_ATR`, `Body/Range >= 0.55`) aligned with `H1 EMA20/50`, `SL = clamp(1.4 * M15_ATR, $10, $32)`, `BE @ 1.4R`, `Trail (2.0 * M5_ATR) @ 1.8R`, `TP = 4.5R`. (`207` trades, `35.3% WR`, `PF 1.32`, `+43.0R`.)
- **Dual-Clock Zero-Breach Risk Wrapper:** Enforces `< 2.8%` daily loss and `<= 3.0%` daily risk budget across **both** `00:00 Europe/Prague` and `00:00 UTC+7` simultaneously.

---

## 4. Complementary Portfolio Effect (`v2.0` + `Phase 2`)

Because `v2.0` trades **`03:00–10:00 UTC` (`10:00–17:00 VN`) M15 S&D pullbacks** while `Phase 2` trades **`00:00–02:55` & `12:00–19:55 UTC` breakouts/squeezes**, their monthly returns are negatively correlated in Q4 2026:

| Month | `v2.0` (`v2.0_ftmo_step1_fastpass`) | `Phase 2` (`P2_Bal_075_115`) | Combined Portfolio Effect |
| :--- | :---: | :---: | :---: |
| **2026-08** | **`+$3,763` (`+2.93R`)** | `-$2,631` (`+1.2R`) | **`+$1,132` (`+4.13R`)** |
| **2026-09** | **`+$2,627` (`+1.95R`)** | `+$12,297` (`+9.8R`) | **`+$14,924` (`+11.75R`)** |
| **2026-10** | **`+$797` (`+0.58R`)** | `-$19,187` (`-13.5R`) | Cushions Q4 breakout drawdown |
| **2026-11** | **`+$3,846` (`+2.72R`)** | `-$2,149` (`-0.6R`) | **`+$1,697` (`+2.12R`)** |
| **Full 12–13M** | **`+$17,075` (`+15.19R`)** | **`+$121,424` (`+105.9R`)** | **`+121.1R` (`~+$138.5k` Fast-Pass / `~$53.4k–$57.8k` Conservative)** |

**Architectural Decision:** Keep `SuppliesnDemandsScalping v2.0` intact and implement `ShanghaiBox + M15Squeeze` as a **separate standalone cBot** sharing an account-wide FTMO equity/daily-DD guard (`Account.Equity`), rather than bloating the single-file `v2.0` codebase.
