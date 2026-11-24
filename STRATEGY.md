# Strategy Specification — XAUUSD Supply & Demand Day-Scalping (FTMO 2-Step)

## 1. Platform & Cloud Architecture
- **Robot Attribute:** `[Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None, DefaultSymbolName = "XAUUSD", DefaultTimeFrame = "M5")]`.
- **Cloud-Safe Guarantees:** Single-file C# implementation (`SuppliesnDemandsScalping/SuppliesnDemandsScalping.cs`) with zero network calls, zero file I/O, zero `LocalStorage`, and zero UI popups.
- **Restart & State Recovery:** All runtime trade metadata (initial `R` risk, setup tier, zone ID) is encoded in order comments (`CultureInfo.InvariantCulture`) and restored seamlessly on `OnStart()` from `Positions` and `History`.
- **Execution Cadence:**
  - `OnBarClosed()`: Resolves strictly closed bar offset (`0` vs `1` via `ResolveLastClosedBarOffset`), deduplicates by `closedBarOpenUtc`, updates `H1` directional bias, updates `M15` (Tier 1) and `M5` (Tier 2) Supply & Demand zone lifecycles, evaluates `M5` confirmation triggers during the active window, and manages closed-bar trailing stops.
  - `OnTick()`: Enforces daily reset, real-time FTMO daily loss circuit breaker (`-1.00%`), realized daily profit lock (`+0.75%`), hard equity profit cap (`+1.00%`), Green-Day Protection floor (`+0.40%` trigger -> `+0.15%` floor), `19:00 UTC+7` (`12:00 UTC`) hard session flatten, `50%` partial close at `+1.0R`, and breakeven move.

---

## 2. Trading Schedule & Session Rules (Vietnam Time `UTC+7` / Server `UTC`)

| Rule | Vietnam Time (`UTC+7`) | Server Time (`UTC`) | Behavior |
| :--- | :--- | :--- | :--- |
| **Active Trading Window** | `09:00 – 19:00` | `02:00 – 12:00` | Covers Asian/Tokyo momentum and London session; avoids erratic NY news whipsaws. |
| **New Entry Cutoff** | `09:00 – 18:45` | `02:00 – 11:45` | Stops opening *new* trades 15 minutes before session close so fresh entries aren't immediately flattened. |
| **End-of-Window Hard Close** | `19:00` | `12:00` | Immediately flattens all open positions and clears armed triggers. Zero overnight or rollover exposure. |
| **Daily Accounting Reset** | `00:00 UTC+7` (or `00:00 CE(S)T` FTMO server day) | `17:00 UTC` (or `Europe/Prague` midnight) | Configurable daily reset mode (`VietnamUtc7` or `FtmoPrague`) for exact FTMO daily drawdown parity. |

---

## 3. Multi-Timeframe Hierarchy & Hybrid Dual-Tier Zone Engine

### A. H1 Directional Bias & Major Structure Filter
- Computed strictly from closed `H1` bars:
  - **EMA(50) + Swing Structure:** Bullish when `H1_Close > H1_EMA50` and `H1` swing structure is `HH/HL`; Bearish when `H1_Close < H1_EMA50` and `H1` swing structure is `LH/LL`.
  - **Optional Counter-Trend Extreme Allowance:** Counter-bias `M15` setups are permitted *only* when price reacts off an unmitigated `H1` Supply/Demand extreme.

### B. Tier 1 (Primary): M15 Supply & Demand Zones
1. **Base Formation (Consolidation / Pivot):**
   - `1` to `4` consecutive closed `M15` candles where each candle satisfies:
     $$\text{Body Size} = |Close - Open| \le 0.8 \times \text{M15\_ATR}_{14}$$
   - **Demand Zone Boundaries:**
     - $\text{Distal (Bottom)} = \min(\text{Low}_{\text{base}})$
     - $\text{Proximal (Top)} = \max(\max(Open_{\text{base}}, Close_{\text{base}}))$
   - **Supply Zone Boundaries:**
     - $\text{Distal (Top)} = \max(\text{High}_{\text{base}})$
     - $\text{Proximal (Bottom)} = \min(\min(Open_{\text{base}}, Close_{\text{base}}))$
   - **Thickness Filter:** $|\text{Proximal} - \text{Distal}| \in [0.3 \times \text{M15\_ATR}_{14},\ 1.8 \times \text{M15\_ATR}_{14}]$.
2. **Explosive Departure, Imbalance (FVG) & BOS Validation:**
   - Within the next `1..3` `M15` candles leaving the base, at least one impulse candle must satisfy:
     $$\text{Body Size} \ge 1.3 \times \text{M15\_ATR}_{14} \quad \text{and} \quad \frac{\text{Body Size}}{\text{Range}} \ge 0.65$$
   - **FVG Validation:** 3-candle Fair Value Gap (`Candle1.High < Candle3.Low` for Demand; `Candle1.Low > Candle3.High` for Supply).
   - **BOS Validation:** Impulse departure closes beyond the most recent local `M15` swing high (Demand) or swing low (Supply).

### C. Tier 2 (Secondary): A-Grade M5 Continuation Zones
- Active **only** when `H1` and `M15` trend biases agree in direction (`EnableTier2M5Zones = true`).
- Captures intraday Asian/London momentum pullbacks into fresh `M5` bases that exhibit both a 3-candle `M5` FVG and an `M5` Break of Structure (`BOS`) aligned with the `H1/M15` trend.

### D. Zone Lifecycle, Freshness & Expiration
- **Closed-Candle Causality:** Zone creation, mitigation, and invalidation happen strictly on source-timeframe closed bars (`M15` for Tier 1, `M5` for Tier 2).
- **Freshness (1st Retest Only):** Only unmitigated (fresh) zones are traded. Once price taps a zone and departs by $\ge 1.0R$, or a trade is taken from it, the zone is marked *Mitigated* and retired.
- **Invalidation:** Deleted immediately if a source-timeframe candle closes beyond its **Distal** line.
- **Max Age Expiry:** `M15` zones expire after `48–72 hours` (`200–300` M15 bars); `M5` zones expire after `12–24 hours` (`144–288` M5 bars).
- **Same-Side Overlap Suppression:** Overlapping zones on the same side prioritize the freshest, highest-quality zone.

---

## 4. M5 Confirmation Trigger & Pre-Entry Filters

When price taps an active zone during `09:00 – 18:45 UTC+7` without closing beyond its Distal line, the `M5` trigger engine evaluates two institutional confirmation patterns on `M5` bar close:

1. **Trigger A — M5 Rejection / Engulfing Candle:**
   - **Demand (Long):** `M5` bar dips into the Demand zone, closes bullish ($Close > Open$), engulfs the prior candle's body or closes above the prior `M5` high, and closes in the upper `35%` of its total range.
   - **Supply (Short):** `M5` bar spikes into the Supply zone, closes bearish ($Close < Open$), engulfs the prior candle's body or closes below the prior `M5` low, and closes in the lower `35%` of its total range.
2. **Trigger B — M5 Micro-CHOCH / Micro-BOS:**
   - While reacting inside the zone, an `M5` bar closes across the most recent internal `M5` micro-swing high (Demand) or micro-swing low (Supply).

### Pre-Entry Safety Guards
- **Spread Guard:** Current `Symbol.Spread` $\le \text{MaxSpreadPrice}$ (e.g., `$0.65` / `6.5` pips) and $\le \text{MaxSpreadM5Atr} \times \text{M5\_ATR}_{14}$.
- **Over-Extension Guard:** If entering at the `M5` confirmation close places Entry $> 1.2 \times \text{ZoneHeight}$ away from the Distal line (or exceeds `MaxSlM5Atr`), skip the setup to protect R:R.
- **Cooldown:** Enforce `MinBarsBetweenTrades` (`M5` bars) after any closed trade.

---

## 5. Trade Management, Position Sizing & FTMO Daily Protection Matrix

### Stop Loss & Position Sizing
- **Stop Loss:** Placed beyond the **Zone Distal Line** (or `M5` trigger wick extreme, whichever is safer) $\pm (0.25 \times \text{M5\_ATR}_{14} + \text{Spread})$, clamped within `[MinSlPrice, MaxSlAtr * M5_ATR14]`.
- **Dynamic Lot Sizing (`0.25%` Risk):**
  $$\text{Volume} = \text{NormalizeVolumeInUnits}\left(\frac{\text{Account.Balance} \times 0.0025}{\text{SL Distance} \times \text{TickValue} / \text{TickSize}}\right)$$
  *(Capped at `85%` of free margin; rounded cleanly so a `50%` partial close obeys `Symbol.VolumeInUnitsMin` and `VolumeInUnitsStep`).*

### Partial Close, Breakeven & Final Target
- **TP1 (`+1.0R`):** Close **`50%`** of position volume (`+0.125%` banked) and move remaining SL to **Breakeven** (`Entry ± BreakevenBufferTicks`).
- **TP2 (`+2.5R`):** Final target for the remaining `50%` (optional closed-bar structural/ATR trailing stop after `+1.5R`).
- **Expected R-Multiples:** Full Win = `+1.75R` (`+0.4375%`), Partial Win = `+0.525R` (`+0.131%`), Full Loss = `-1.00R` (`-0.25%`).

### FTMO Daily Protection Matrix

| Daily Rule | Default | Action Taken |
| :--- | :---: | :--- |
| **Risk Per Trade** | `0.25%` | Dynamic balance-based sizing (`-1.0R = -0.25%`) |
| **Daily Profit Target (Soft Lock)** | **`+0.75%`** (`+3R`) | Stop opening new trades once realized daily PnL reaches `+0.75%` |
| **Daily Hard Profit Cap (Equity Flatten)** | **`+1.00%`** (`+4R`) | Immediately close open runners if Realized + Floating daily PnL hits `+1.00%` |
| **Green-Day Protection** | **`+0.40%` -> `+0.15%`** | Once realized daily PnL reaches `+0.40%` (~1 full win), raise daily loss floor to `+0.15%` |
| **Daily Max Loss Circuit Breaker** | **`-1.00%`** (`-4R`) | Hard stop for the day (leaves `4.0%` safety margin below FTMO's `5.0%` limit) |
| **Max Trades / Consecutive Losses / Concurrent** | `5` / `2` / `1` | Prevents overtrading on choppy range days and eliminates correlated double-risk |

---

## 6. On-Chart Visuals & Live FTMO HUD Overlay
- **Zone Rectangles:** Translucent Teal/Green (`Demand`) and Crimson/Red (`Supply`) boxes with deterministic instance-scoped object names (`Solid` border = Fresh, `Dashed` = Mitigated), tagged with `[M15]` or `[M5]`.
- **Trade Markers:** Entry arrow, SL line, `+1.0R` Partial TP line, and `+2.5R` Final Target line.
- **Live HUD Panel (Top-Right / Top-Left):** Displays Vietnam Time (`UTC+7`), Session Status (`ACTIVE` / `TARGET LOCKED` / `LOSS LOCKED` / `CLOSED`), `H1/M15` Trend Bias, Daily PnL (`$` & `%`) vs. `+0.75%` Target / `+1.00%` Cap / `-1.00%` Limit, Green-Day Lock state, Trades Today, and Active Zone count.
- **Backtest Speed Toggle:** `EnableChartVisuals` (`true` live, `false` during fast optimization).

---

## 5B. `v2.0.0` 4-Pillar FTMO Fast-Pass Extensions (`80` Parameters)

1. **Setup B — S&D Breaker / Flip Zones (`EnableBreakerFlipZones`):** When an unmitigated `M15` Supply/Demand zone is impulsively broken (`Close` beyond Distal), it flips into an opposite-side Breaker zone for retest entries (`+18` trades, `PF 1.64` Full / `1.68` OOS / `1.27` Stress in `v2.0_ftmo_breaker_cushion`).
2. **Setup C — Base Compression Breakout (`EnableBaseBreakoutSetup`):** Optional tight-base compression -> displacement breakout trigger aligned with `H1` bias.
3. **Uncapped `5.0R` Fat-Tail Runner (`v1.1+` / `v2.0`):** Replaces `50%` partial at `1.0R` with `PartialClosePercent = 0.0`, `BreakevenTriggerRR = 1.5`, `TrailingTriggerRR = 1.8`, and `TargetRR = 5.0` to capture Gold's asymmetric trend extensions (`PF 1.99`, `OOS PF 2.38`, `STRESS PF 1.65`).
4. **Dynamic Profit-Cushion Risk Scaling (`EnableProfitCushionScaling`):** Starts at `RiskPercent` (`0.50%–0.75%`) and scales up to `CushionRiskPercent` (`1.00%–1.25%`) *only* after account equity builds `>= ProfitCushionThresholdPercent` (`+1.5%` to `+2.0%`) above `StartingAccountBalance`, automatically reverting to base risk on drawdown.
5. **BE Pyramid Add-On & Smart Session-End Runner:** `EnableBreakevenPyramidAddon` permits a second same-direction position once existing positions are at breakeven; `EnableSmartSessionEndRunner` locks `+0.50R` (`SmartRunnerLockR`) at `19:00 VN` for runners `>= +0.80R` (`SmartRunnerMinProfitR`) through `RunnerHardCloseHourVn = 22`.

---

## 7. Quantitative Research Reference
- See [`INVERSE_CANDLE_DISCOVERY.md`](INVERSE_CANDLE_DISCOVERY.md) for the 2026-11-24 inverse historical candle-mining study (`ShanghaiBox` + `M15Squeeze` ensemble) evaluating 30-day FTMO Step-1 pass rates (`41.8%–48.1%`) and how `v2.0.0` hedges Q4 breakout drawdowns as a complementary portfolio engine.
