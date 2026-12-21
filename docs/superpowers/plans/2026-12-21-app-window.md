# victus-ctl App Window Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Normal app window with an editable fan-curve UI, smart fan floor, no mark.

**Architecture:** Task 1 (C# core: floor, config, bridge) and Task 2 (page) run in parallel on disjoint files against the protocol in the spec. Task 3 (coordinator) converts the WebView2 popup into a window and wires the new commands.

**Tech Stack:** .NET 8 WinForms + WebView2, xUnit, single-file HTML.

**Spec:** `docs/superpowers/specs/2026-12-21-victus-ctl-app-window-design.md`

## Global Constraints

- Smart floor: < 50 °C → 0 %; ≥ 50 °C → 20 %; back to 0 % only < 46 °C; 95 °C max-fan rule unchanged; implausible temp → max fan unchanged.
- Curve rules: exactly 5 points; temps strictly increasing in [30,100]; percents in [0,100], non-decreasing.
- `Config.FanControl` default stays false.
- Page: single file, no network, Turkish copy, navy + gradient theme from the previous plan, no mark, reduced motion respected, min viewport 900×600, no page scroll at 900×600 or 1000×650.

## Review Focus

1. Floor flapping around 50 °C → hysteresis prevents 0↔20 oscillation. (Task 1 `Floor_Hysteresis`.)
2. Hand-edited config with an invalid curve → load falls back to that kind's default. (Task 1 `Load_InvalidCurve_FallsBackToDefault`.)
3. Page sends a curve with 4 points / decreasing temps / NaN → ignored. (Task 1 `Parse_Curve_Invalid_*`.)
4. Dragging a point past its neighbour → page clamps between neighbours. (Task 2 step 4 check.)
5. Manual 0 % at 60 °C → sends 20 % (floor). (Task 1 `Manual_Zero_At60_Is20`.)

---

### Task 1: Core — smart floor, curve validation, bridge

**Files:** Modify `src/VictusCtl/Core/FanController.cs`, `src/VictusCtl/Core/Config.cs`, `src/VictusCtl/UI/Bridge.cs`; Tests in `tests/VictusCtl.Tests/FanControllerTests.cs`, `ConfigTests.cs`, `BridgeTests.cs`, `FanCurveTests.cs`.

**Interfaces (produces):**
- `public static bool Config.IsValidCurve(IReadOnlyList<double[]> pts)` — spec rules.
- `public static List<double[]> Config.DefaultCurve(CurveKind k)`.
- `Config.Load`: any invalid curve kind → its default.
- `FanController`: floor per Global Constraints (field-based hysteresis), `public double CurrentFloor { get; }` (0 or 20).
- `PanelCommand` gains `CurveKind? Kind = null, double[][]? Points = null`; `Bridge.Parse` handles `curve` (valid only per `Config.IsValidCurve`, kind parsed exactly as enum name) and `curveReset` (needs kind); `fanManual` clamps 0–100.
- `PanelSnapshot` gains `IReadOnlyDictionary<CurveKind, List<double[]>> FanCurves, CurveKind ActiveCurve, double FanFloorStopBelow, double FanFloor`; `ToStateJson` emits `fanCurves` (keys as enum names), `activeCurve`, `fanFloor:{stopBelow,floor}`; keep `fanCurve`.

- [ ] Step 1: tests — `Floor_Below50_AllowsZero` (Quiet curve edited to 0 % at 40 °C reading → `SetFanLevel(0,0)`), `Floor_At50_Is20` (same curve, 50 °C → level 10), `Floor_Hysteresis` (50 → 48 stays 10; 45 → 0), `Manual_Zero_At60_Is20`, `Manual_Zero_At40_IsZero`, `IsValidCurve_*` (valid; 4 points; equal temps; decreasing %; temp 25; NaN), `Load_InvalidCurve_FallsBackToDefault`, `Parse_Curve_Valid`, `Parse_Curve_Invalid_*` (4 points, decreasing temps, NaN/strings, bad kind), `Parse_CurveReset`, `Parse_FanManual_ClampsZeroTo100` (−5 → 0, 150 → 100), `ToState_HasCurvesAndFloor`. Update existing tests that assumed the fixed 20 % floor at low temps (e.g. `Tick_QuietCurveCold_NeverSendsLevelZero` becomes: Quiet default at 30 °C → level 10 because default Quiet starts at 20 %; `Tick_ManualZero_IsFlooredAt20Percent` uses 50 °C).
- [ ] Step 2: run, see FAIL. Step 3: implement. Step 4: `dotnet test` all PASS. No commit.

### Task 2: app.html — window layout + curve editor

**Files:** Rename `src/VictusCtl/Web/panel.html` → keep path `panel.html` (resource name unchanged), rewrite layout.

- [ ] Step 1: responsive layout for ≥900×600: header (wordmark only, no mark), left column modes (vertical list, big), main: temps row, fan section with large chart.
- [ ] Step 2: curve editor: tabs Sessiz / Normal / Agresif (default = `activeCurve`), 5 draggable handles (pointer + keyboard: arrow keys move focused point 1 °C / 1 %), clamped between neighbours and within rules, live operating-point dot on the active curve, `<50 °C` zone shaded "fan durabilir", 20 % floor line from 50 °C, "Varsayılana dön". On drag end post `{type:"curve",kind,points}`; reset posts `curveReset`.
- [ ] Step 3: auto/manual: target % large, RPMs prominent; manual slider 0–100 with hint "50°C altında fan durabilir, üstünde en az %20".
- [ ] Step 4: mock: add `fanCurves`, `activeCurve`, `fanFloor`; verify at 900×600 and 1000×650: no scroll, no console errors, drag clamps at neighbours, keyboard moves points, no NaN/null text.

### Task 3: Window (coordinator, after 1–2)

**Files:** `UI/WebPanel.cs` → `UI/MainWindow.cs` (sizable, taskbar, dark title bar, close hides), `UI/TrayApp.cs` (open window on start unless `--tray`; tray menu "Aç"/"Çıkış"; handle `curve`/`curveReset`; snapshot new fields), `Program.cs` (`--tray`), `UI/Autostart.cs` (task runs with `--tray`).

- [ ] Step 1: implement; build 0 errors; tests PASS; commit.
- [ ] Step 2: evidence run (axe, screenshots at 1000×650), commit.
